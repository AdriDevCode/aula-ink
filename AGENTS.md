# Aula Ink · Instrucciones del proyecto

Lee [CONTINUAR.md](CONTINUAR.md) antes de modificar Aula Ink. Reúne el estado de la entrega, el mapa del código, la compilación y las pruebas. Dentro de `D:\PROJECT`, consulta también el `CLAUDE.md` de esa carpeta si está disponible.

- Conserva el arranque en Escritorio con Cursor activo y tinta negra preparada (pedido del autor en 0.1.5), los tres modos en un clic y el paso de clics en Cursor. Al volver de Configuración la pizarra sigue como estaba. Esc deja la herramienta y vuelve al Cursor; nunca cierra la pizarra. Toda acción nueva de la barra necesita un atajo en ClassroomShortcuts y debe aparecer en la hoja F1. La barra comienza abajo a la derecha, admite orientación horizontal y vertical, y se oculta y muestra con el mismo atajo.
- Conserva los archivos de trazos existentes, la presión que entrega Windows Ink y la diferencia entre los colores de paleta y los personalizados. Cambiar de fondo conserva los trazos de la página.
- Usa [Build-AulaInk.ps1](Build-AulaInk.ps1) para preparar la entrega WinForms x64. Valida con los scripts de [tests](tests/) y prueba el ZIP extraído si cambias el arranque o el empaquetado. Distingue entradas sintéticas, pruebas con ratón real y pruebas con una tableta física.
- Guarda los cambios de código y documentación en el repositorio. Mantén los binarios generados en `release/` y el trabajo temporal en `build/`. Para probar arranque o configuración, usa una copia extraída o un perfil separado.
- Mantén la marca AdriDev y los avisos de [licencia MIT](license.txt). `origin` es el fork público https://github.com/AdriDevCode/aula-ink y `upstream` es ppInk, el repositorio de origen. Cualquier publicación requiere una petición explícita.
- Si el usuario pide revisión con Opus, indica el alcance a Claude Code u OpenCode, distingue revisión de edición y verifica localmente los cambios que produzca.
