# Battery Widget

Widget nativo y ligero para Windows 11 que muestra el porcentaje de batería siempre visible en la esquina inferior derecha.

## Compilar

Requiere .NET 10 SDK:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true
```

El ejecutable autónomo queda en `bin\Release\net10.0-windows\win-x64\publish\BatteryWidget.exe`. Incluye .NET Desktop Runtime, por lo que se puede ejecutar aunque el runtime no esté instalado globalmente.

## Uso

Al ejecutar, aparece solo el widget y el icono de Battery Widget en el área de notificación. El widget puede mostrar el porcentaje de batería, la hora local en formato de 24 horas y el porcentaje de memoria RAM física usada. Cada dato se puede activar o desactivar en Ajustes. El interruptor de la esquina superior derecha activa el movimiento lento tipo logo de DVD; vuelve a pulsarlo para detenerlo. La velocidad se ajusta en Ajustes. El menú del icono permite abrir los ajustes, mostrar/ocultar el widget, activar el inicio con Windows y cerrar el widget. Cerrar detiene la aplicación durante la sesión actual; Windows la iniciará de nuevo al siguiente inicio de sesión si el autoarranque está activado. Haz clic derecho en el widget para abrir los ajustes. El widget se puede arrastrar para cambiar su ubicación cuando el movimiento esté apagado. Mantén el puntero encima para ver el tiempo restante estimado o la ayuda del interruptor.

Los ajustes permiten cambiar tamaño, velocidad de movimiento, margen, opacidad y tamaño del texto con barras deslizantes; personalizar fondo y borde; asignar colores para carga, descarga, batería baja y crítica; y elegir una imagen distinta para cuatro niveles configurables de batería. Se puede seleccionar cada imagen con el botón o arrastrarla desde el Explorador a su zona de destino. El contorno de la imagen refleja el estado actual de la batería. Las preferencias se guardan en `%AppData%\BatteryWidget\settings.json`.

El color indica el estado: verde cargando, amarillo descargando, naranja con batería baja (20% o menos) y rojo en nivel crítico (10% o menos).
