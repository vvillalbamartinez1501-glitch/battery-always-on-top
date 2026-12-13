# Battery Widget

Widget nativo y ligero para Windows 11 que muestra el porcentaje de batería siempre visible en la esquina inferior derecha.

## Compilar

Requiere .NET 10 SDK:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true
```

El ejecutable autónomo queda en `bin\Release\net10.0-windows\win-x64\publish\BatteryWidget.exe`. Incluye .NET Desktop Runtime, por lo que se puede ejecutar aunque el runtime no esté instalado globalmente.

## Uso

Al ejecutar, aparece solo el widget y el icono de Battery Widget en el área de notificación. El widget puede mostrar el porcentaje de batería, la hora local en formato de 24 horas y el porcentaje de memoria RAM física usada. Cada dato se puede activar o desactivar en Ajustes. El menú del icono permite abrir los ajustes, mostrar/ocultar el widget, activar el inicio con Windows y salir. Haz clic derecho en el widget para abrir los ajustes. El widget se puede arrastrar para cambiar su ubicación. Mantén el puntero encima para ver el tiempo restante estimado.

Los ajustes permiten cambiar tamaño, margen a los bordes, color y grosor del borde con barras deslizantes, y elegir una imagen distinta para cuatro niveles configurables de batería. También se pueden personalizar los colores de carga y descarga; el contorno de la imagen refleja el estado de batería con esos mismos colores. Las preferencias se guardan en `%AppData%\BatteryWidget\settings.json`.

El color indica el estado: verde cargando, amarillo descargando, naranja con batería baja (20% o menos) y rojo en nivel crítico (10% o menos).
