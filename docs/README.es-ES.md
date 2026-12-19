# Reproducción privada para Jellyfin 12.4

Para una cuenta de navegación privada, elige **Incógnito** en el panel del complemento. Cada política se vincula al identificador de la cuenta y sobrevive a los cambios de nombre.

![Reproducción privada](../packaging/private-playback.png)

**Importante antes de actualizar** — Al iniciar el servidor y al guardar la configuración, se borran permanentemente las posiciones de reanudación de los elementos de la biblioteca para las cuentas con el progreso desactivado. Esto también se aplica a la configuración heredada de la beta. Una cuenta normal conserva sus datos.

## Actualización desde 1.0

Conserva el repositorio y el archivo de configuración. Actualiza a **1.1.0.0** desde el catálogo, reinicia Jellyfin y recarga el panel. Busca por nombre o ID y pulsa la fila de la cuenta. Las ediciones se conservan al buscar y cambiar de página. Para revisarlas, limpia los filtros y elige **Cuenta → Cambios sin guardar**. Al pulsar **Guardar** se aplicarán todas, incluidas las que estén fuera de la vista. [Guía de configuración y criterios de diseño](CONFIGURACION.md).

## Actualización desde la beta

1. Haz una copia de seguridad de Jellyfin y conserva el archivo `plugins/configurations/Jellyfin.Plugin.PrivatePlayback.xml`.
2. Comprueba que el servidor esté en **12.4**. La beta 0.9.0 solo funciona en 10.11.11. Evita reproducir contenido privado durante el cambio de versión.
3. En **Panel de control → Complementos → Repositorios**, conserva el repositorio anterior o añade **Private Playback** con [este manifiesto](https://raw.githubusercontent.com/FcoMGX/jellyfin-plugin-private-playback/main/manifest.json).
4. En **Catálogo → Private Playback**, instala **1.1.0.0** y reinicia Jellyfin. La beta tenía las actualizaciones automáticas desactivadas. Esta primera actualización puede requerir selección manual en el catálogo.
5. Abre el complemento y comprueba que la protección esté activa y que el servidor indique **12.4.0.0**. Elige la cuenta, selecciona **Incógnito**, guarda y vuelve a abrir el panel.

## Qué recuerda cada cuenta

| Modo | Efecto |
| --- | --- |
| Normal | Jellyfin guarda los datos según sus ajustes habituales. |
| Historial privado | Borra la posición de reanudación y conserva el estado de visto, el contador y la última fecha. Hereda la selección del modo privado de la beta. |
| Incógnito | Aplica el borrado de progreso de Historial privado y conserva la selección previa de audio y subtítulos. Evita las nuevas entradas de inicio y fin de reproducción del usuario principal en la actividad del panel. |
| Personalizado | Permite elegir por separado si se actualizan el progreso, el estado de visto y el historial. |

Los favoritos y las valoraciones se pueden seguir cambiando. La barra funciona en directo. Al salir, el contenido protegido empieza desde el principio. Si el panel indica que quedan posiciones pendientes, comprueba los permisos y la disponibilidad de la biblioteca y vuelve a guardar. Para borrar también el estado de visto, el contador y la fecha, detén la reproducción y abre **Datos de reproducción existentes**. Revisa la vista previa y el nombre de la cuenta antes de confirmar. La limpieza es irreversible y conserva los favoritos, las valoraciones y las pistas. Las entradas de actividad antiguas y los datos de otros complementos permanecen intactos.

## Límites importantes

El administrador puede ver sesiones en directo. Los registros de diagnóstico, el cliente, el proxy y otros complementos pueden guardar títulos. La página avisa si reconoce complementos activos de informes o sincronización. Revisa sus exclusiones por usuario por separado. Los registros de autenticación y seguridad siguen funcionando.

El complemento oculta los botones compatibles de visto y no visto en Jellyfin Web servido por el propio servidor. Recarga la página tras instalarlo. El cambio se hace en memoria y los archivos del cliente se mantienen intactos. Otros clientes, aplicaciones nativas, cachés o políticas de contenido estrictas pueden seguir mostrando esos botones. El servidor aplica la protección aunque el botón aparezca.

En Incógnito e Historial privado se vacían las listas generales de «A continuación» y «Seguir viendo». Jellyfin Web oculta también «Seguir escuchando», «Seguir leyendo» y las listas de música reciente y frecuente de la vista clásica. Se filtran las recomendaciones de películas basadas en reproducciones previas. Se mantienen los favoritos y la navegación entre episodios. El modo personalizado aplica cada opción por separado.

El historial anterior puede seguir siendo visible en fichas y filtros hasta que lo borres expresamente. El complemento no borra el historial del navegador ni controla los datos locales de otros clientes.

El panel sigue el idioma de la interfaz web. Admite inglés, español, portugués, francés, italiano, chino tradicional, japonés, ruso, coreano, alemán, hindi, árabe, bengalí y urdu. El árabe y el urdu se muestran de derecha a izquierda.

Si el estado está inactivo o la configuración es inválida, Jellyfin puede volver a guardar el historial. Restaura una copia válida del XML con el servidor detenido. Comprueba el estado después de cada actualización. Si la protección de actividad aparece como no disponible, el panel puede registrar reproducciones.
