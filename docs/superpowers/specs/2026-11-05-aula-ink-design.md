# Aula Ink · Diseño para revisión

Aula Ink es el nombre provisional de una aplicación de Windows para explicar clases en directo. La primera entrega será un fork local y portable de ppInk, compilado para x64. La base revisada es el commit 01e2de0e42ca46dfdd03ae3ed29ad224872f29d7. La distribución incluirá la licencia MIT y los créditos de ppInk y gInk.

## Uso en clase

- Escritorio permite dibujar sobre el contenido visible, como PowerPoint, un PDF o el navegador. Cursor deja interactuar con la aplicación de debajo y Lápiz devuelve el control de dibujo a Aula Ink.
- Oscura y Blanca abren un fondo de pizarra en un clic. La selección de fondo y Borrar pizarra son acciones distintas. Los trazos de la página actual se conservan al cambiar de modo.
- Los colores de la paleta tienen variantes claras y oscuras. La tinta principal alterna entre casi blanco y azul tinta. Los trazos creados con estos colores predefinidos se pueden presentar con su variante del fondo actual. Los colores personalizados y los trazos de archivos previos conservan sus valores originales.
- El ratón admite trazo de grosor fijo. Un lápiz digital compatible con Windows Ink utiliza la presión que entregue el dispositivo. La validación física se documentará cuando haya una tableta disponible.
- Páginas, deshacer, rehacer, borrador, formas, texto, selección, imágenes, zoom, captura y guardar/abrir trazos siguen accesibles. Los diálogos y herramientas avanzadas se agrupan por tarea y mantienen sus atajos y rutas existentes.

## Interfaz

- Barra flotante oscura con bordes redondeados, apariencia de cristal, iconos lineales y nombres breves. La barra conserva contraste sobre la pizarra blanca y sobre contenido externo.
- Selector Escritorio, Oscura y Blanca siempre visible durante el dibujo. Paleta contextual junto a la barra con color activo y control de grosor.
- Herramientas principales visibles. Formas y Más abren grupos con nombres descriptivos, Ayuda explica qué hace cada acción y muestra los atajos disponibles.
- Animaciones cortas al abrir menús y cambiar el estado de un botón. La tinta responde durante el arrastre y la interfaz respeta la preferencia de movimiento reducido de Windows.
- La maqueta muestra una lección de francés de ejemplo. La aplicación abre con un área de trabajo utilizable para las propias clases.

## Decisiones técnicas y criterios de entrega

1. Compilar el proyecto C# WinForms para x64 con referencias de .NET Framework 4.8 locales al build. El código original compiló con MSBuild y la DLL incluida pasó una prueba focalizada de inicialización de DrawingAttributes e InkOverlay en Windows 11 25H2, build 26200.9711. La prueba integral de la aplicación sigue pendiente. Si una instalación sin ajustes de sistema falla, verificar la carga efectiva de la DLL y reevaluar el motor antes de cerrar la entrega.
2. Extender la interfaz en torno al flujo existente de FormCollection, Root y FormDisplay. Encauzar cada botón nuevo por la misma acción que usa el teclado o la interfaz previa. Mantener una ruta comprobable para las herramientas avanzadas.
3. Separar el fondo seleccionado del comando de borrar y de los trazos editables. Resolver qué fondo se dibuja en el render principal y en la captura. Verificar los trazos de fondo heredados identificados por ISBACKGROUND_GUID, el orden de dibujo, la carga de páginas y los datos de deshacer. Los colores de paleta se identifican por su función al crearlos. El contraste se aplica al presentar y exportar la página sin alterar el color personalizado del archivo.
4. Probar escritorio y paso de clics con otra ventana activa, los tres cambios de modo con trazos existentes, deshacer/rehacer, borrar, páginas, capturas y reapertura de archivos originales y nuevos. Comprobar escala y posición de barra al cambiar el DPI. Verificar que una instalación portable arranca con la configuración y recursos de su propia carpeta.
5. Revisar el diff y los resultados con Claude desde OpenCode antes de empaquetar. Separar en la entrega los resultados de ratón, presión simulada si aplica y tableta física.

## Revisión inicial

Claude Sonnet 4.6 desde OpenCode examinó el plan preliminar y las rutas de la barra, entrada, fondo, renderizado y páginas. La revisión destacó la dependencia de Microsoft.Ink, el tratamiento del fondo como trazo y la necesidad de cubrir DPI, capturas e historial. Su hipótesis de un fallo inevitable de Microsoft.Ink en 25H2 no coincidió con la prueba focalizada en esta máquina. La decisión de conservar el motor queda sujeta a la prueba integral.


La distribución fue aprobada con una barra de herramientas más baja.

La barra comienza abajo a la derecha, se puede arrastrar desde el asa y alterna entre horizontal y vertical. Incluye minimizar y restaurar. Ctrl+Alt+G oculta y muestra la barra con el mismo atajo.
