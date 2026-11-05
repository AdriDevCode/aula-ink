# Aula Ink

Pizarra portable para Windows de 64 bits, desarrollada para clases por **AdriDev**.

Abre `AulaInk.exe` desde la carpeta extraída. La barra empieza abajo a la derecha en modo Escritorio. También puedes abrir una pizarra oscura o blanca desde la barra, con colores de tinta adaptados al fondo.

- **Cursor** vuelve a la aplicación que tienes debajo. **Lápiz** activa la escritura.
- Usa los círculos para cambiar de tinta o el selector **Color** para un tono personalizado.
- Arrastra el asa de puntos para mover la barra. El botón de orientación alterna entre horizontal y vertical.
- **Ctrl + Alt + G** alterna entre ocultar y mostrar la barra. También puedes plegarla desde su botón **−**.
- **Formas** abre las herramientas geométricas. **Más** agrupa páginas, capturas y archivos.

La guía portable `ABRIR-AULA-INK.txt` incluye los demás controles. Para generar la entrega desde el código, ejecuta `powershell -ExecutionPolicy Bypass -File .\Build-AulaInk.ps1` con MSBuild instalado. La compilación y el ZIP quedan en `release`.

## Licencia y créditos

Cambios de Aula Ink © 2026 AdriDev. Aula Ink deriva de [ppInk](https://github.com/pubpub-zz/ppInk), de Pubpub-ZZ, y de [gInk](https://github.com/geovens/gInk), de Weizhi Nai. Consulta [la licencia MIT](license.txt).
