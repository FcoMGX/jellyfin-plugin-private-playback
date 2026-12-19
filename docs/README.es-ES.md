# Reproducción privada para Jellyfin 12.4

Para una cuenta de navegación privada, elige **Incógnito** en el panel del complemento. Cada política se vincula al identificador de la cuenta y sobrevive a los cambios de nombre.

![Reproducción privada](../packaging/private-playback.png)

**Haz una copia de seguridad antes de cambiar las políticas.** Al guardar se borran de forma permanente los datos que la cuenta deja de poder conservar. El panel muestra las cuentas y los datos afectados antes de confirmar. Cancelar mantiene los cambios pendientes. Volver al modo Normal permite guardar datos nuevos. Para recuperar los anteriores necesitarás la copia.

## Actualización desde 1.x

Se mantiene el borrado de las posiciones de reanudación que ya estaba activo. **Revisa las cuentas y guarda una vez para activar el borrado ampliado.** Hasta entonces pueden seguir visibles marcas de visto, historial y preferencias anteriores. Después se aplica al guardar y al arrancar. Si hay datos pendientes, comprueba los permisos y la disponibilidad de la biblioteca y vuelve a guardar.

Conserva el repositorio y el archivo de configuración. Actualiza a **2.0.0.0** desde el catálogo, reinicia Jellyfin y recarga el panel. Busca por nombre o ID y pulsa la fila de la cuenta. La lista muestra diez cuentas por página. Los cuatro botones van a la primera página, la anterior, la siguiente y la última. Las ediciones se conservan al buscar y cambiar de página. Para revisarlas, limpia los filtros y elige **Cuenta → Cambios sin guardar**. Al pulsar **Guardar** se aplicarán todas, incluidas las que estén fuera de la vista. [Guía de configuración y criterios de diseño](CONFIGURACION.md).

## Actualización desde la beta

1. Haz una copia de seguridad de Jellyfin y conserva el archivo `plugins/configurations/Jellyfin.Plugin.PrivatePlayback.xml`.
2. Comprueba que el servidor esté en **12.4**. La beta 0.9.0 solo funciona en 10.11.11. Evita reproducir contenido privado durante el cambio de versión.
3. En **Panel de control → Complementos → Repositorios**, conserva el repositorio anterior o añade **Private Playback** con [este manifiesto](https://raw.githubusercontent.com/FcoMGX/jellyfin-plugin-private-playback/main/manifest.json).
4. En **Catálogo → Private Playback**, instala **2.0.0.0** y reinicia Jellyfin. La beta tenía las actualizaciones automáticas desactivadas. Esta primera actualización puede requerir selección manual en el catálogo.
5. Abre el complemento y comprueba que la protección esté activa y que el servidor indique **12.4.0.0**. Elige la cuenta, selecciona **Incógnito**, guarda y vuelve a abrir el panel.

## Qué recuerda cada cuenta

| Modo | Efecto |
| --- | --- |
| Normal | Jellyfin guarda los datos según sus ajustes habituales. |
| Historial privado | Borra y bloquea el progreso, el estado de visto, el contador y la última fecha de reproducción. Permite conservar favoritos, valoraciones y pistas. Mantiene la actividad del panel. |
| Incógnito | Incluye Historial privado. Borra y bloquea también favoritos, valoraciones, «Me gusta» y preferencias de audio y subtítulos de cada título. Bloquea añadir contenido a listas y colecciones. Omite las nuevas entradas de inicio y fin de reproducción del usuario principal en el panel de actividad. |
| Personalizado | Conserva los grupos marcados. Borra y bloquea los que se desmarcan entre progreso, visto e historial. |

Durante la reproducción puedes avanzar, retroceder y cambiar de pista. Al volver a abrir un título con el progreso desactivado se empieza desde el principio. Las listas y colecciones existentes se conservan. Se puede seguir usando la cola temporal.

**Datos de reproducción existentes** permite una limpieza manual independiente de progreso, visto, contador y fecha. Antes de usarla, detén la reproducción y revisa la vista previa y el nombre de la cuenta. Esta operación puntual conserva favoritos, valoraciones y pistas.

## Límites importantes

El administrador puede ver sesiones en directo. Los registros de diagnóstico, el cliente, el proxy y otros complementos pueden guardar títulos. La página avisa si reconoce complementos activos de informes o sincronización. Revisa sus exclusiones por usuario por separado. Los registros de autenticación y seguridad siguen funcionando.

El complemento oculta los botones compatibles de visto y no visto en Jellyfin Web servido por el propio servidor. Recarga la página tras instalarlo. El cambio se hace en memoria y los archivos del cliente se mantienen intactos. Otros clientes, aplicaciones nativas, cachés o políticas de contenido estrictas pueden seguir mostrando esos botones. El servidor aplica la protección aunque el botón aparezca.

En Incógnito e Historial privado se vacían las listas generales de «A continuación» y «Seguir viendo». Jellyfin Web oculta también «Seguir escuchando», «Seguir leyendo» y las listas de música reciente y frecuente de la vista clásica. Se filtran las recomendaciones de películas basadas en reproducciones previas. Se mantiene la navegación entre episodios. El modo personalizado aplica cada opción por separado.

En Incógnito se ocultan los accesos compatibles a Favoritos, las acciones para guardar en listas y colecciones y las sugerencias del buscador. [Jellyfin Web 12.4](https://github.com/jellyfin/jellyfin-web/blob/v12.4/src/apps/legacy/features/search/api/useSearchSuggestions.ts) genera las sugerencias con favoritos, valoraciones positivas y títulos aleatorios. En el flujo oficial revisado no encontramos un historial persistente de consultas que eliminar. Se puede buscar con normalidad. La consulta puede aparecer en la URL de la página, el navegador, los registros técnicos o las cachés de las aplicaciones. El complemento no borra esos datos.

El panel sigue el idioma de la interfaz web. Admite inglés, español, portugués, francés, italiano, chino tradicional, japonés, ruso, coreano, alemán, hindi, árabe, bengalí y urdu. El árabe y el urdu se muestran de derecha a izquierda.

Si el estado está inactivo o la configuración es inválida, Jellyfin puede volver a guardar el historial. Restaura una copia válida del XML con el servidor detenido. Comprueba el estado después de cada actualización. Si la protección de actividad aparece como no disponible, el panel puede registrar reproducciones.
