#!/usr/bin/env bash
set -euo pipefail

project_root=$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)
jellyfin_bin_dir=${JELLYFIN_BIN_DIR:?Set JELLYFIN_BIN_DIR to the extracted Jellyfin binary directory.}
if [[ -n "${FFMPEG_PATH:-}" ]]; then
    ffmpeg_path="$FFMPEG_PATH"
else
    ffmpeg_path=$(command -v ffmpeg || true)
fi
[[ -n "$ffmpeg_path" && -x "$ffmpeg_path" ]] || {
    printf 'FFmpeg was not found. Install FFmpeg or set FFMPEG_PATH.\n' >&2
    exit 127
}
plugin_zip=${PRIVATE_PLAYBACK_PLUGIN_ZIP:-}
test_root=${PRIVATE_PLAYBACK_TEST_ROOT:-$(mktemp -d)}
mkdir -p "$test_root"
test_root=$(cd "$test_root" && pwd -P)
base_url=http://127.0.0.1:18396
plugin_id=bb23ffd1-026a-4598-8133-e77ae50ccad7
server_pid=
run_number=0

cleanup() {
    if [[ -n "$server_pid" ]] && kill -0 "$server_pid" 2>/dev/null; then
        kill -TERM "$server_pid" 2>/dev/null || true
        for _ in $(seq 1 50); do
            kill -0 "$server_pid" 2>/dev/null || break
            sleep 0.1
        done
        kill -KILL "$server_pid" 2>/dev/null || true
        wait "$server_pid" 2>/dev/null || true
    fi
}
trap cleanup EXIT

fail() {
    printf 'FAIL: %s\n' "$1" >&2
    exit 1
}

pass() {
    printf 'PASS: %s\n' "$1"
}

api() {
    local method=$1
    local path=$2
    local token=${3:-}
    local data=${4:-}
    local args=(-fsS --noproxy '*' --connect-timeout 3 --max-time 30 -X "$method" -H 'Accept: application/json')
    if [[ -n "$token" ]]; then
        args+=(-H "Authorization: MediaBrowser Token=\"$token\"")
    fi
    if [[ -n "$data" ]]; then
        args+=(-H 'Content-Type: application/json' --data "$data")
    fi
    curl "${args[@]}" "$base_url$path" || fail "$method $path failed"
}

assert_forbidden() {
    local method=$1 path=$2 token=$3 data=${4:-} status
    local args=(-sS --noproxy '*' --connect-timeout 3 --max-time 30 -X "$method"
        -H "Authorization: MediaBrowser Token=\"$token\"" -o /dev/null -w '%{http_code}')
    if [[ -n "$data" ]]; then
        args+=(-H 'Content-Type: application/json' --data "$data")
    fi
    status=$(curl "${args[@]}" "$base_url$path")
    [[ "$status" == 403 ]] || fail "$method $path should be forbidden, got $status"
}

auth() {
    local username=$1
    local password=$2
    local device_id=$3
    curl -fsS --noproxy '*' --connect-timeout 3 --max-time 30 \
        -H 'Content-Type: application/json' \
        -H "Authorization: MediaBrowser Client=\"PrivatePlaybackTests\", Device=\"Integration\", DeviceId=\"$device_id\", Version=\"2.0.0\"" \
        --data "{\"Username\":\"$username\",\"Pw\":\"$password\"}" \
        "$base_url/Users/AuthenticateByName"
}

start_server() {
    run_number=$((run_number + 1))
    local console_log="$test_root/server-console-$run_number.log"
    HTTP_PROXY=http://127.0.0.1:9 \
    HTTPS_PROXY=http://127.0.0.1:9 \
    ALL_PROXY=http://127.0.0.1:9 \
    http_proxy=http://127.0.0.1:9 \
    https_proxy=http://127.0.0.1:9 \
    all_proxy=http://127.0.0.1:9 \
    NO_PROXY=localhost,127.0.0.1,::1 \
    no_proxy=localhost,127.0.0.1,::1 \
    "$jellyfin_bin_dir/jellyfin" \
        -d "$test_root/data" \
        -c "$test_root/config" \
        -C "$test_root/cache" \
        -l "$test_root/log" \
        -w "$jellyfin_bin_dir/jellyfin-web" \
        --ffmpeg "$ffmpeg_path" \
        --nonetchange \
        >"$console_log" 2>&1 &
    server_pid=$!

    for attempt in $(seq 1 90); do
        if grep -q 'Startup complete' "$console_log" \
            && curl -fsS --noproxy '*' --connect-timeout 1 --max-time 2 "$base_url/System/Info/Public" >/dev/null 2>&1; then
            return
        fi
        if ! kill -0 "$server_pid" 2>/dev/null; then
            tail -80 "$console_log" >&2
            fail "Jellyfin exited during startup"
        fi
        sleep 1
    done
    fail "Jellyfin did not become ready"
}

stop_server() {
    kill -TERM "$server_pid"
    for _ in $(seq 1 100); do
        kill -0 "$server_pid" 2>/dev/null || break
        sleep 0.1
    done
    if kill -0 "$server_pid" 2>/dev/null; then
        kill -KILL "$server_pid"
    fi
    wait "$server_pid" || true
    server_pid=
}

assert_private_baseline() {
    local json=$1
    jq -e \
        '.PlaybackPositionTicks == 0 and .Played == false and .PlayCount == 0
         and .LastPlayedDate == null and .IsFavorite == false and .Rating == null and .Likes == null' \
        <<<"$json" >/dev/null || fail "protected playback baseline changed"
}

wait_for_next_up() {
    local user_id=$1
    local token=$2
    local series=$3
    local expected_episode=$4
    local next_up
    local next_up_id
    for _ in $(seq 1 60); do
        next_up=$(api GET "/Shows/NextUp?UserId=$user_id&SeriesId=$series&Limit=5" "$token")
        next_up_id=$(jq -r '(.Items // .items)[0].Id // (.Items // .items)[0].id // empty' <<<"$next_up")
        [[ "$next_up_id" == "$expected_episode" ]] && return 0
        sleep 0.5
    done

    return 1
}

plugin_dll="$project_root/src/Jellyfin.Plugin.PrivatePlayback/bin/Release/net10.0/Jellyfin.Plugin.PrivatePlayback.dll"
[[ -f "$plugin_dll" ]] || fail "build the Release plugin before running integration tests"
[[ -x "$jellyfin_bin_dir/jellyfin" ]] || fail "Jellyfin executable was not found"
version_output=$("$jellyfin_bin_dir/jellyfin" --version 2>&1 || true)
[[ "$version_output" == *"12.4.0.0"* ]] || fail "Jellyfin must be exactly 12.4.0.0"

plugin_dir="$test_root/data/plugins/Private Playback_2.0.0.0"
media_dir="$test_root/media"
episode_dir="$test_root/television/Integration Show/Season 01"
mkdir -p "$plugin_dir" "$media_dir" "$episode_dir" "$test_root/config" "$test_root/cache" "$test_root/log"
[[ ! -e "$test_root/config/network.xml" ]] || fail "use a fresh test directory"
cat > "$test_root/config/network.xml" <<'XML'
<NetworkConfiguration>
    <LocalNetworkAddresses><string>127.0.0.1</string></LocalNetworkAddresses>
    <InternalHttpPort>18396</InternalHttpPort>
    <PublicHttpPort>18396</PublicHttpPort>
    <AutoDiscovery>false</AutoDiscovery>
    <EnableRemoteAccess>false</EnableRemoteAccess>
</NetworkConfiguration>
XML
if [[ -n "$plugin_zip" ]]; then
    [[ -f "$plugin_zip" ]] || fail "the requested installable ZIP does not exist"
    unzip -q "$plugin_zip" -d "$plugin_dir"
else
    cp "$plugin_dll" "$plugin_dir/"
    cp "$project_root/packaging/meta.json" "$project_root/packaging/private-playback.png" "$plugin_dir/"
fi
[[ -f "$plugin_dir/Jellyfin.Plugin.PrivatePlayback.dll" ]] || fail "the staged package has no plugin assembly"
[[ -f "$plugin_dir/meta.json" ]] || fail "the staged package has no plugin manifest"
"$ffmpeg_path" -hide_banner -loglevel error -y \
    -f lavfi -i color=c=navy:size=320x180:rate=2 \
    -f lavfi -i sine=frequency=880:sample_rate=8000 \
    -t 360 -c:v libx264 -preset ultrafast -pix_fmt yuv420p -c:a aac -shortest \
    "$media_dir/private-playback-test.mp4"
cp "$media_dir/private-playback-test.mp4" "$episode_dir/Integration Show - S01E01.mp4"
cp "$media_dir/private-playback-test.mp4" "$episode_dir/Integration Show - S01E02.mp4"

start_server
public_info=$(api GET '/System/Info/Public')
jq -e '(.Version // .version) == "12.4.0"' <<<"$public_info" >/dev/null || fail "unexpected server version"

api GET '/Startup/User' >/dev/null
api POST '/Startup/User' '' '{"Name":"IntegrationAdmin","Password":"admin-pass"}' >/dev/null
api POST '/Startup/Configuration' '' '{"ServerName":"Private Playback Integration","UICulture":"en-GB","MetadataCountryCode":"GB","PreferredMetadataLanguage":"en"}' >/dev/null
api POST '/Startup/RemoteAccess' '' '{"EnableRemoteAccess":false,"EnableAutomaticPortMapping":false}' >/dev/null
api POST '/Startup/Complete' >/dev/null

admin_auth=$(auth IntegrationAdmin admin-pass admin-device)
admin_token=$(jq -er '.AccessToken // .accessToken' <<<"$admin_auth")
admin_id=$(jq -er '.User.Id // .user.id' <<<"$admin_auth")
private_user=$(api POST '/Users/New' "$admin_token" '{"Name":"PrivateUser","Password":"private-pass"}')
normal_user=$(api POST '/Users/New' "$admin_token" '{"Name":"NormalUser","Password":"normal-pass"}')
private_id=$(jq -er '.Id // .id' <<<"$private_user")
normal_id=$(jq -er '.Id // .id' <<<"$normal_user")

encoded_media=$(jq -rn --arg value "$media_dir" '$value | @uri')
encoded_television=$(jq -rn --arg value "$test_root/television" '$value | @uri')
api POST "/Library/VirtualFolders?name=Integration&collectionType=movies&paths=$encoded_media&refreshLibrary=false" "$admin_token" '{}' >/dev/null
api POST "/Library/VirtualFolders?name=IntegrationTV&collectionType=tvshows&paths=$encoded_television&refreshLibrary=true" "$admin_token" '{}' >/dev/null
item_id=
episode_one_id=
episode_two_id=
season_id=
series_id=
for attempt in $(seq 1 90); do
    if (( attempt == 7 )); then api POST "/Library/Refresh" "$admin_token" >/dev/null; fi
    items=$(api GET "/Items?UserId=$admin_id&Recursive=true&IncludeItemTypes=Movie&Fields=Path" "$admin_token")
    item_id=$(jq -r '(.Items // .items)[0].Id // (.Items // .items)[0].id // empty' <<<"$items")
    episodes=$(api GET "/Items?UserId=$admin_id&Recursive=true&IncludeItemTypes=Episode&SortBy=IndexNumber&SortOrder=Ascending" "$admin_token")
    episode_one_id=$(jq -r 'first((.Items // .items)[] | select((.IndexNumber // .indexNumber) == 1) | (.Id // .id)) // empty' <<<"$episodes")
    episode_two_id=$(jq -r 'first((.Items // .items)[] | select((.IndexNumber // .indexNumber) == 2) | (.Id // .id)) // empty' <<<"$episodes")
    season_id=$(jq -r 'first((.Items // .items)[] | select((.IndexNumber // .indexNumber) == 1) | (.SeasonId // .seasonId)) // empty' <<<"$episodes")
    series_id=$(jq -r 'first((.Items // .items)[] | select((.IndexNumber // .indexNumber) == 1) | (.SeriesId // .seriesId)) // empty' <<<"$episodes")
    [[ -n "$item_id" && -n "$episode_one_id" && -n "$episode_two_id" && -n "$season_id" && -n "$series_id" ]] && break
    sleep 1
done
[[ -n "$item_id" ]] || fail "synthetic movie was not imported"
[[ -n "$episode_two_id" && -n "$season_id" && -n "$series_id" ]] || fail "synthetic television series was not imported"
pass "Jellyfin 12.4.0 loaded the plugin package and synthetic movie/episode media"

private_auth_a=$(auth PrivateUser private-pass private-device-a)
private_auth_b=$(auth PrivateUser private-pass private-device-b)
normal_auth=$(auth NormalUser normal-pass normal-device)
private_token_a=$(jq -er '.AccessToken // .accessToken' <<<"$private_auth_a")
private_token_b=$(jq -er '.AccessToken // .accessToken' <<<"$private_auth_b")
normal_token=$(jq -er '.AccessToken // .accessToken' <<<"$normal_auth")

api POST "/UserItems/$item_id/UserData" "$private_token_a" \
    '{"PlaybackPositionTicks":20000000,"Played":true,"PlayCount":2,"LastPlayedDate":"2026-01-01T00:00:00Z","IsFavorite":true,"Rating":9}' >/dev/null

api POST "/UserItems/$item_id/UserData" "$normal_token" \
    '{"PlaybackPositionTicks":400000000,"Played":false,"PlayCount":2,"LastPlayedDate":"2026-01-03T00:00:00Z","IsFavorite":true,"Rating":7}' >/dev/null
normal_before=$(api GET "/UserItems/$item_id/UserData" "$normal_token")
api POST "/UserPlayedItems/$episode_one_id" "$private_token_a" >/dev/null
api GET "/UserItems/$item_id/UserData" "$private_token_a" | jq -e '.Played and .IsFavorite and .Rating == 9 and .PlayCount == 2 and .PlaybackPositionTicks > 0' >/dev/null || fail "private seed"
plugin_configuration=$(jq -cn \
    --arg private_id "$private_id" \
    --arg normal_id "$normal_id" \
    '{SchemaVersion:2,UserPolicies:[
      {UserId:$private_id,LastKnownName:"PrivateUser",Mode:3,RememberProgress:false,RememberWatched:false,RecordHistory:false},
      {UserId:$normal_id,LastKnownName:"NormalUser",Mode:0,RememberProgress:true,RememberWatched:true,RecordHistory:true}
    ]}')
history_configuration=$(jq '.UserPolicies[0].Mode = 1' <<<"$plugin_configuration")
api POST "/Plugins/$plugin_id/Configuration" "$admin_token" "$history_configuration" >/dev/null
api GET "/UserItems/$item_id/UserData" "$private_token_a" | jq -e '.Played == false and .IsFavorite and .Rating == 9 and .PlayCount == 0 and .LastPlayedDate == null and .PlaybackPositionTicks == 0' >/dev/null || fail "private history should preserve marks"
api DELETE "/UserFavoriteItems/$item_id" "$private_token_a" | jq -e '.IsFavorite == false' >/dev/null || fail "private history unmark"
api POST "/UserFavoriteItems/$item_id" "$private_token_a" | jq -e '.IsFavorite' >/dev/null || fail "private history favourite"
api POST "/UserItems/$item_id/Rating?likes=true" "$private_token_a" | jq -e '.Likes' >/dev/null || fail "private history like"
api GET "/UserItems/$episode_one_id/UserData" "$private_token_a" | jq -e '.Played == false and .PlayCount == 0' >/dev/null || fail "old watched episode survived"
pass "private history immediately clears old playback fields and allows favourite and rating changes"
api POST "/Plugins/$plugin_id/Configuration" "$admin_token" "$plugin_configuration" >/dev/null
status=$(api GET '/PrivatePlayback/Status' "$admin_token")
jq -e '(.IsActive // .isActive) == true and (.ActivityFilterAvailable // .activityFilterAvailable) == true and (.ServerVersion // .serverVersion) == "12.4.0.0"' <<<"$status" >/dev/null \
    || fail "exact-version enforcement is not active"

[[ "$(api GET "/UserItems/$item_id/UserData" "$normal_token")" == "$normal_before" ]] || fail "policy activation changed a normal user's existing state"
non_admin_status=$(curl -sS --noproxy '*' --connect-timeout 3 --max-time 30 -o /dev/null -w '%{http_code}' -H "Authorization: MediaBrowser Token=\"$private_token_a\"" "$base_url/PrivatePlayback/Status")
[[ "$non_admin_status" == "403" ]] || fail "administrative endpoint accepted a normal user"
api GET "/Plugins/$plugin_id/2.0.0.0/Image" "$admin_token" | cmp - "$project_root/packaging/private-playback.png" || fail "plugin image unavailable"
for locale in en-GB es-ES pt-PT it-IT fr-FR ru-RU ja-JP ko-KR zh-TW de-DE hi-IN ar-SA bn-BD ur-PK; do
    api GET "/web/ConfigurationPage?name=PrivatePlayback.i18n.$locale.json" "$admin_token" | jq -e '.ModeIncognito and .DeleteProgress and .Search and .PendingCount and .NoMatches and .First and .Last and .Migration and .ClearPersonalMarks' >/dev/null || fail "missing locale $locale"
done
pass "the packaged catalog image and all 14 translations are accessible"
page=$(api GET '/web/ConfigurationPage?name=Private%20Playback' "$admin_token")
grep -q 'privatePlaybackConfigurationPage' <<<"$page" || fail "configuration page was not served"
grep -q 'ppQuery' <<<"$page" || fail "user search was not served"
api GET '/web/ConfigurationPage?name=PrivatePlayback.config.css' "$admin_token" | cmp - "$project_root/src/Jellyfin.Plugin.PrivatePlayback/Configuration/Web/config.css" || fail "configuration styles unavailable"
pass "the dashboard serves the user search and scoped configuration stylesheet"
api GET /PrivatePlayback/Me/Controls "$private_token_a" | jq -e '.HideWatched and .HideResume and .HideHistory and .IsIncognito' >/dev/null || fail "private watched control"
api GET /PrivatePlayback/Me/Controls "$normal_token" | jq -e '.HideWatched == false and .HideResume == false and .HideHistory == false and .IsIncognito == false' >/dev/null || fail "normal watched control"
assert_private_baseline "$(api GET "/UserItems/$item_id/UserData" "$private_token_a")"
jq -e '.CleanupPending == false' <<<"$status" >/dev/null || fail "incomplete deletion"
api GET "/UserItems/Resume?UserId=$private_id" "$private_token_a" | jq -e '.Items | length == 0' >/dev/null || fail "old progress in Continue Watching"
pass "Incognito clears existing favourites and likes without affecting a normal user"
pass "administrative API and configuration page are protected and available"

saved_configuration=$(api GET "/Plugins/$plugin_id/Configuration" "$admin_token")
jq -e '.UserPolicies[0].Mode == "Incognito" or .UserPolicies[0].Mode == 3' <<<"$saved_configuration" >/dev/null \
    || fail "configured Incognito mode did not round-trip"
for path in "/UserItems/$item_id" "/Users/$private_id/Items/$item_id"; do
    assert_forbidden POST "$path/UserData" "$private_token_a" '{"PlaybackPositionTicks":80000000,"Played":true,"PlayCount":9,"IsFavorite":true,"Rating":9}'
    assert_forbidden POST "$path/Rating?likes=true" "$private_token_a"
    assert_forbidden POST "$path/Rating?likes=false" "$private_token_a"
    assert_forbidden DELETE "$path/Rating" "$private_token_a"
done
for path in "/UserFavoriteItems/$item_id" "/Users/$private_id/FavoriteItems/$item_id" "/UserPlayedItems/$item_id" "/Users/$private_id/PlayedItems/$item_id"; do
    assert_forbidden POST "$path" "$private_token_a"
    assert_forbidden DELETE "$path" "$private_token_a"
done
assert_forbidden POST "/Playlists" "$private_token_a" '{"Name":"Private list"}'
assert_forbidden POST "/Collections?name=Private" "$private_token_a"
api DELETE "/UserFavoriteItems/$item_id" "$normal_token" | jq -e '.IsFavorite == false' >/dev/null || fail "normal unmark"
api POST "/UserFavoriteItems/$item_id" "$normal_token" | jq -e '.IsFavorite' >/dev/null || fail "normal favourite"
api POST "/UserItems/$item_id/Rating?likes=false" "$normal_token" | jq -e '.Likes == false' >/dev/null || fail "normal rating"
api POST "/UserItems/$item_id/UserData" "$normal_token" '{"Rating":7}' >/dev/null
pass "modern and legacy writes are forbidden in Incognito and normal actions still work"
manual_pids=()
for index in $(seq 1 8); do
    if (( index % 2 == 0 )); then
        assert_forbidden POST "/UserPlayedItems/$item_id" "$private_token_a" >/dev/null &
    else
        assert_forbidden POST "/UserPlayedItems/$item_id" "$private_token_b" >/dev/null &
    fi
    manual_pids+=("$!")
done
for manual_pid in "${manual_pids[@]}"; do
    wait "$manual_pid"
done
private_after_manual_race=$(api GET "/UserItems/$item_id/UserData" "$private_token_b")
assert_private_baseline "$private_after_manual_race"
private_resume_before=$(api GET "/UserItems/Resume?UserId=$private_id&Limit=20" "$private_token_a")
private_resume_before_ids=$(jq -c '(.Items // .items) | map(.Id // .id) | sort' <<<"$private_resume_before")
pass "direct, repeated and concurrent manual watched changes are filtered server-side"

# Exercise actual media delivery alongside the client playback reports.
api GET "/Videos/$item_id/stream.mp4?static=true" "$private_token_a" > "$test_root/direct.mp4"
cmp "$media_dir/private-playback-test.mp4" "$test_root/direct.mp4"
api GET "/Videos/$item_id/stream.ts?static=false&VideoCodec=h264&AudioCodec=aac&AllowVideoStreamCopy=true&AllowAudioStreamCopy=true&PlaySessionId=remux01" "$private_token_a" > "$test_root/remux.ts"
api GET "/Videos/$item_id/stream.ts?static=false&VideoCodec=h264&AudioCodec=aac&AllowVideoStreamCopy=false&EnableAutoStreamCopy=false&PlaySessionId=small01&MaxWidth=160&MaxHeight=90&VideoBitRate=180000" "$private_token_a" > "$test_root/small.ts"
for video in remux small; do
    "$ffmpeg_path" -v error -xerror -i "$test_root/$video.ts" -frames:v 1 -f null -
done
ffprobe_path=$(dirname "$ffmpeg_path")/ffprobe
[[ -x "$ffprobe_path" ]] || ffprobe_path=$(command -v ffprobe)
for pair in remux:320 small:160; do
    width=$("$ffprobe_path" -v error -select_streams v:0 -show_entries stream=width -of json "$test_root/${pair%:*}.ts" | jq -er '.streams[0].width')
    [[ "$width" == "${pair#*:}" ]] || fail "unexpected video width for $pair"
done
assert_private_baseline "$(api GET "/UserItems/$item_id/UserData" "$private_token_a")"
pass "direct MP4, remux and downscaled transcode decode without changing the private baseline"

start_payload_a=$(jq -cn --arg item "$item_id" '{ItemId:$item,PositionTicks:20000000,PlayMethod:"DirectPlay",PlaySessionId:"private-a",CanSeek:true}')
start_payload_b=$(jq -cn --arg item "$item_id" '{ItemId:$item,PositionTicks:30000000,PlayMethod:"DirectPlay",PlaySessionId:"private-b",CanSeek:true}')
api POST '/Sessions/Playing' "$private_token_a" "$start_payload_a" >/dev/null
api POST '/Sessions/Playing' "$private_token_b" "$start_payload_b" >/dev/null
api POST '/Sessions/Playing/Progress' "$private_token_a" "${start_payload_a/20000000/90000000}" >/dev/null &
progress_a=$!
api POST '/Sessions/Playing/Progress' "$private_token_b" "${start_payload_b/30000000/100000000}" >/dev/null &
progress_b=$!
wait "$progress_a"
wait "$progress_b"
api GET /Sessions "$admin_token" | jq -e --arg item "$item_id" --arg user "$private_id" \
    'any(.[]; .UserId == $user and .NowPlayingItem.Id == $item and .PlayState.PositionTicks > 0)' >/dev/null || fail "live playback missing for administrator"
pass "administrator sees the current private title and live position"
stop_payload_a=$(jq -cn --arg item "$item_id" '{ItemId:$item,PositionTicks:3500000000,PlaySessionId:"private-a"}')
stop_payload_b=$(jq -cn --arg item "$item_id" '{ItemId:$item,PositionTicks:115000000,PlaySessionId:"private-b"}')
api POST '/Sessions/Playing/Stopped' "$private_token_a" "$stop_payload_a" >/dev/null
api POST '/Sessions/Playing/Stopped' "$private_token_b" "$stop_payload_b" >/dev/null
private_after_sessions=$(api GET "/UserItems/$item_id/UserData" "$private_token_a")
assert_private_baseline "$private_after_sessions"
private_resume_after=$(api GET "/UserItems/Resume?UserId=$private_id&Limit=20" "$private_token_b")
private_resume_after_ids=$(jq -c '(.Items // .items) | map(.Id // .id) | sort' <<<"$private_resume_after")
[[ "$private_resume_after_ids" == "$private_resume_before_ids" ]] || fail "private playback changed Continue Watching"
pass "simultaneous partial/completed private sessions leave playback state and Continue Watching unchanged"

wait_for_next_up "$private_id" "$private_token_a" "$series_id" "$episode_one_id" \
    || fail "unexpected initial private Next Up episode"
episode_start=$(jq -cn --arg item "$episode_one_id" '{ItemId:$item,PositionTicks:0,PlayMethod:"DirectPlay",PlaySessionId:"private-episode",CanSeek:true}')
episode_stop=$(jq -cn --arg item "$episode_one_id" '{ItemId:$item,PositionTicks:3500000000,PlaySessionId:"private-episode"}')
api POST '/Sessions/Playing' "$private_token_a" "$episode_start" >/dev/null
api POST '/Sessions/Playing/Stopped' "$private_token_a" "$episode_stop" >/dev/null
private_episode_data=$(api GET "/UserItems/$episode_one_id/UserData" "$private_token_b")
jq -e \
    '(.PlaybackPositionTicks // .playbackPositionTicks) == 0
     and (.Played // .played // false) == false
     and (.PlayCount // .playCount) == 0
     and (.LastPlayedDate // .lastPlayedDate) == null' \
    <<<"$private_episode_data" >/dev/null || fail "completed private episode changed playback state"
wait_for_next_up "$private_id" "$private_token_b" "$series_id" "$episode_one_id" \
    || fail "private episode playback changed Next Up"
private_season=$(api GET "/Users/$private_id/Items/$season_id" "$private_token_a")
private_series=$(api GET "/Users/$private_id/Items/$series_id" "$private_token_a")
jq -e '(.UserData // .userData).UnplayedItemCount == 2' <<<"$private_season" >/dev/null \
    || fail "private season aggregate changed"
jq -e '(.UserData // .userData).UnplayedItemCount == 2' <<<"$private_series" >/dev/null \
    || fail "private series aggregate changed"
pass "completed private episode leaves episode, season, series and Next Up unchanged"

normal_start=$(jq -cn --arg item "$item_id" '{ItemId:$item,PositionTicks:0,PlayMethod:"DirectPlay",PlaySessionId:"normal-a",CanSeek:true}')
normal_progress=$(jq -cn --arg item "$item_id" '{ItemId:$item,PositionTicks:600000000,PlayMethod:"DirectPlay",PlaySessionId:"normal-a",CanSeek:true}')
normal_stop=$(jq -cn --arg item "$item_id" '{ItemId:$item,PositionTicks:600000000,PlaySessionId:"normal-a"}')
api POST '/Sessions/Playing' "$normal_token" "$normal_start" >/dev/null
api POST '/Sessions/Playing/Progress' "$normal_token" "$normal_progress" >/dev/null
api POST '/Sessions/Playing/Stopped' "$normal_token" "$normal_stop" >/dev/null
normal_data=$(api GET "/UserItems/$item_id/UserData" "$normal_token")
jq -e \
    '(.PlaybackPositionTicks // .playbackPositionTicks) == 600000000
     and (.Played // .played // false) == false
     and (.PlayCount // .playCount) >= 1
     and ((.LastPlayedDate // .lastPlayedDate) != null)' \
    <<<"$normal_data" >/dev/null \
    || fail "normal user playback state was not persisted: $(jq -c . <<<"$normal_data")"
activity=$(api GET '/System/ActivityLog/Entries?Limit=100' "$admin_token")
jq -e --arg private "$private_id" --arg normal "$normal_id" '
    [(.Items // .items)[] | select(.Type | test("Playback"))] as $plays
    | all($plays[]; .UserId != $private)
      and any($plays[]; .UserId == $normal and .Type == "VideoPlayback")
      and any($plays[]; .UserId == $normal and .Type == "VideoPlaybackStopped")
      and any(.Items[]; .UserId == $private and (.Type | test("Authentication|Session")))' \
    <<<"$activity" >/dev/null || fail "activity isolation or login reporting failed"
pass "Incognito omits media activity while normal playback and authentication remain recorded"

normal_resume=$(api GET "/UserItems/Resume?UserId=$normal_id&Limit=20" "$normal_token")
jq -e --arg item "$item_id" 'any((.Items // .items)[]; (.Id // .id) == $item)' <<<"$normal_resume" >/dev/null \
    || fail "normal progress did not appear in Continue Watching"
normal_manual=$(api POST "/UserPlayedItems/$item_id" "$normal_token")
jq -e '(.Played // .played // false) == true and (.PlaybackPositionTicks // .playbackPositionTicks) == 0' \
    <<<"$normal_manual" >/dev/null || fail "normal manual watched change was not persisted"
api DELETE "/UserPlayedItems/$item_id" "$normal_token" | jq -e '.Played == false' >/dev/null || fail "normal unwatch action rejected"
api POST "/UserItems/$item_id/UserData" "$normal_token" '{"PlaybackPositionTicks":650000000,"PlayCount":3,"IsFavorite":true,"Rating":7}' >/dev/null
normal_before_cleanup=$(api GET "/UserItems/$item_id/UserData" "$normal_token")
normal_episode=$(api POST "/UserPlayedItems/$episode_one_id" "$normal_token")
jq -e '(.Played // .played // false) == true' <<<"$normal_episode" >/dev/null \
    || fail "normal episode watched change was not persisted"
wait_for_next_up "$normal_id" "$normal_token" "$series_id" "$episode_two_id" \
    || fail "normal Next Up did not advance to episode two"
normal_season=$(api GET "/Users/$normal_id/Items/$season_id" "$normal_token")
normal_series=$(api GET "/Users/$normal_id/Items/$series_id" "$normal_token")
jq -e '(.UserData // .userData).UnplayedItemCount == 1' <<<"$normal_season" >/dev/null \
    || fail "normal season aggregate did not change"
jq -e '(.UserData // .userData).UnplayedItemCount == 1' <<<"$normal_series" >/dev/null \
    || fail "normal series aggregate did not change"
pass "normal user persists progress/manual watched state and updates Continue Watching/Next Up aggregates"

api POST "/UserItems/$item_id/UserData" "$admin_token" '{"PlayCount":3,"Played":true,"IsFavorite":true,"Rating":9}' >/dev/null
preview=$(api GET "/PrivatePlayback/Users/$admin_id/PlaybackData/Preview" "$admin_token")
jq -e '(.AffectedItemCount // .affectedItemCount) == 1' <<<"$preview" >/dev/null || fail "cleanup preview count was unexpected"
cleanup_result=$(api POST "/PrivatePlayback/Users/$admin_id/PlaybackData/Clear" "$admin_token" '{"Confirmation":"CLEAR_PLAYBACK_DATA"}')
jq -e '(.ClearedItemCount // .clearedItemCount) == 1' <<<"$cleanup_result" >/dev/null || fail "cleanup did not clear one item"
cleanup_again=$(api POST "/PrivatePlayback/Users/$admin_id/PlaybackData/Clear" "$admin_token" '{"Confirmation":"CLEAR_PLAYBACK_DATA"}')
jq -e '(.ClearedItemCount // .clearedItemCount) == 0' <<<"$cleanup_again" >/dev/null || fail "cleanup was not idempotent"
admin_clean=$(api GET "/UserItems/$item_id/UserData" "$admin_token")
jq -e \
    '(.PlaybackPositionTicks // .playbackPositionTicks) == 0
     and (.Played // .played // false) == false
     and (.PlayCount // .playCount) == 0
     and (.LastPlayedDate // .lastPlayedDate) == null
     and (.IsFavorite // .isFavorite) == true
     and (.Rating // .rating) == 9' \
    <<<"$admin_clean" >/dev/null || fail "cleanup changed unrelated user data: $admin_clean"
private_resume_clean=$(api GET "/UserItems/Resume?UserId=$private_id&Limit=20" "$private_token_a")
jq -e --arg item "$item_id" 'all((.Items // .items)[]; (.Id // .id) != $item)' <<<"$private_resume_clean" >/dev/null \
    || fail "cleanup left the item in Continue Watching"
[[ "$(api GET "/UserItems/$item_id/UserData" "$normal_token")" == "$normal_before_cleanup" ]] || fail "private cleanup changed another account"
pass "destructive cleanup previews, preserves unrelated fields and is idempotent"

configuration_file="$test_root/data/plugins/configurations/Jellyfin.Plugin.PrivatePlayback.xml"
[[ -f "$configuration_file" ]] || fail "plugin configuration was not persisted"
stop_server

start_server
admin_auth=$(auth IntegrationAdmin admin-pass admin-device-restart)
admin_token=$(jq -er '.AccessToken // .accessToken' <<<"$admin_auth")
private_auth_a=$(auth PrivateUser private-pass private-device-restart)
private_token_a=$(jq -er '.AccessToken // .accessToken' <<<"$private_auth_a")
normal_auth=$(auth NormalUser normal-pass normal-device-restart)
normal_token=$(jq -er '.AccessToken // .accessToken' <<<"$normal_auth")
assert_forbidden POST "/UserItems/$item_id/UserData" "$private_token_a" '{"PlaybackPositionTicks":33000000,"Played":true,"PlayCount":3}' >/dev/null
after_restart=$(api GET "/UserItems/$item_id/UserData" "$private_token_a")
jq -e '(.PlaybackPositionTicks // .playbackPositionTicks) == 0 and (.Played // .played // false) == false and (.PlayCount // .playCount) == 0' <<<"$after_restart" >/dev/null \
    || fail "policy did not survive restart"
private_episode_restart=$(api GET "/UserItems/$episode_one_id/UserData" "$private_token_a")
jq -e '(.Played // .played // false) == false and (.PlayCount // .playCount) == 0' <<<"$private_episode_restart" >/dev/null \
    || fail "private episode state changed after restart"
wait_for_next_up "$private_id" "$private_token_a" "$series_id" "$episode_one_id" \
    || fail "private Next Up changed after restart"
normal_episode_restart=$(api GET "/UserItems/$episode_one_id/UserData" "$normal_token")
jq -e '(.Played // .played // false) == true' <<<"$normal_episode_restart" >/dev/null \
    || fail "normal episode state was lost after restart"
api GET "/UserItems/$item_id/UserData" "$normal_token" | jq -e '.PlaybackPositionTicks == 650000000 and .IsFavorite and .Rating == 7 and .PlayCount == 3 and .Played == false' >/dev/null || fail "normal progress, history or rating lost at restart"
pass "configuration, private protection, normal watched state and Next Up survive a real restart"
stop_server

cp "$configuration_file" "$configuration_file.valid"
printf '<PluginConfiguration><SchemaVersion>' >"$configuration_file"
start_server
admin_auth=$(auth IntegrationAdmin admin-pass admin-device-corrupt)
admin_token=$(jq -er '.AccessToken // .accessToken' <<<"$admin_auth")
status=$(api GET '/PrivatePlayback/Status' "$admin_token")
jq -e '.IsActive == false' <<<"$status" >/dev/null || fail "corrupt configuration claims protection"
private_auth_a=$(auth PrivateUser private-pass private-device-corrupt)
private_token_a=$(jq -er '.AccessToken // .accessToken' <<<"$private_auth_a")
api POST "/UserItems/$item_id/UserData" "$private_token_a" '{"PlaybackPositionTicks":33000000,"Played":true,"PlayCount":3,"IsFavorite":true,"Rating":9}' >/dev/null
api POST "/UserPlayedItems/$episode_one_id" "$private_token_a" >/dev/null
wait_for_next_up "$private_id" "$private_token_a" "$series_id" "$episode_two_id" || fail "episode history missing before recovery"
api GET "/Shows/NextUp?UserId=$private_id" "$private_token_a" | jq -e '.Items | length > 0' >/dev/null || fail "no prior Next Up results"
corrupt_result=$(api GET "/UserItems/$item_id/UserData" "$private_token_a")
jq -e '(.PlaybackPositionTicks // .playbackPositionTicks) == 33000000 and (.PlayCount // .playCount) == 3' <<<"$corrupt_result" >/dev/null \
    || fail "corrupt configuration did not fall back to normal behaviour"
grep -q 'configuration is invalid; all users will retain normal Jellyfin behavior' "$test_root/server-console-$run_number.log" \
    || fail "corrupt configuration was not logged"
pass "corrupt configuration fails safely to normal Jellyfin behaviour"
stop_server

mv "$configuration_file.valid" "$configuration_file"
start_server
private_auth_a=$(auth PrivateUser private-pass private-device-recovered)
private_token_a=$(jq -er '.AccessToken // .accessToken' <<<"$private_auth_a")
assert_private_baseline "$(api GET "/UserItems/$item_id/UserData" "$private_token_a")"
assert_forbidden POST "/UserItems/$item_id/UserData" "$private_token_a" '{"PlaybackPositionTicks":44000000,"Played":false,"PlayCount":4}' >/dev/null
for feed in "/Shows/NextUp" "/UserItems/Resume" "/Users/$private_id/Items/Resume"; do
    api GET "$feed" "$private_token_a" | jq -e '.TotalRecordCount == 0 and (.Items | length == 0)' >/dev/null || fail "private playback section was visible"
done
wait_for_next_up "$private_id" "$private_token_a" "$series_id" "$episode_one_id" || fail "per-series navigation unavailable"
normal_auth=$(auth NormalUser normal-pass normal-device-recovered)
normal_token=$(jq -er '.AccessToken // .accessToken' <<<"$normal_auth")
for feed in "/Shows/NextUp" "/UserItems/Resume"; do
    api GET "$feed" "$normal_token" | jq -e '.Items | length > 0' >/dev/null || fail "normal playback section was hidden"
done
pass "private Next Up and resume feeds hidden, normal feeds and per-series navigation preserved"
for route in "/UserPlayedItems/$item_id" "/Users/$private_id/PlayedItems/$item_id"; do
    assert_forbidden DELETE "$route" "$private_token_a"
done
api GET "/UserItems/Resume?UserId=$private_id" "$private_token_a" | jq -e '.Items | length == 0' >/dev/null || fail "direct progress update restored Continue Watching"
pass "direct resume and both current and legacy unwatch requests leave protected history unchanged"
recovered_result=$(api GET "/UserItems/$item_id/UserData" "$private_token_a")
jq -e '(.PlaybackPositionTicks // .playbackPositionTicks) == 0 and (.Played // .played // false) == false and (.PlayCount // .playCount) == 0' <<<"$recovered_result" >/dev/null \
    || fail "restored policy did not resume protection"
pass "restoring valid configuration clears progress, watched status, history, favourites and ratings"

stop_server
grep -q 'Loaded plugin: Private Playback 2.0.0.0' "$test_root/server-console-1.log" || fail "plugin load evidence missing"
if grep -Eqi 'Private Playback.*(malfunctioned|failed to load|unhandled)' "$test_root"/server-console-*.log; then
    fail "plugin-related startup error found in logs"
fi

mv "$plugin_dir" "$test_root/removed-plugin"
start_server
if grep -q 'Loaded plugin: Private Playback' "$test_root/server-console-$run_number.log"; then
    fail "plugin still loaded after its installation directory was removed"
fi
private_auth_a=$(auth PrivateUser private-pass private-device-uninstalled)
private_token_a=$(jq -er '.AccessToken // .accessToken' <<<"$private_auth_a")
assert_private_baseline "$(api GET "/UserItems/$item_id/UserData" "$private_token_a")"
pass "protected state verified after restart without the plugin"
api POST "/UserItems/$item_id/UserData" "$private_token_a" '{"PlaybackPositionTicks":550000000,"Played":true,"PlayCount":5}' >/dev/null
uninstalled_result=$(api GET "/UserItems/$item_id/UserData" "$private_token_a")
jq -e \
    '(.PlaybackPositionTicks // .playbackPositionTicks) == 550000000
     and (.Played // .played // false) == true
     and (.PlayCount // .playCount) == 5' \
    <<<"$uninstalled_result" >/dev/null || fail "Jellyfin UserData was not operational after uninstall"
normal_auth=$(auth NormalUser normal-pass normal-device-uninstalled)
normal_token=$(jq -er '.AccessToken // .accessToken' <<<"$normal_auth")
normal_episode_uninstalled=$(api GET "/UserItems/$episode_one_id/UserData" "$normal_token")
jq -e '(.Played // .played // false) == true' <<<"$normal_episode_uninstalled" >/dev/null \
    || fail "normal user data changed after uninstall"
pass "server and existing per-user UserData remain operational after plugin uninstall"
stop_server

printf 'Integration test root: %s\n' "$test_root"
printf 'All Private Playback integration tests passed.\n'
