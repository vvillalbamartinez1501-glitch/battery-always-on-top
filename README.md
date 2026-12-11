# Battery Widget

Widget nativo y ligero para Windows 11 que muestra el porcentaje de batería siempre visible en la esquina inferior derecha.

## Compilar

Requiere .NET 10 SDK:

```powershell
dotnet publish -c Release -r win-x64 --self-contained false
```

El ejecutable queda en `bin\Release\net8.0-windows\win-x64\publish\BatteryWidget.exe`.

## Uso

Al ejecutar, aparece solo el widget y el icono de Battery Widget en el área de notificación. El menú del icono permite mostrar/ocultar el widget, activar el inicio con Windows y salir. El widget se puede arrastrar para cambiar su ubicación. Mantén el puntero encima para ver el tiempo restante estimado.

El color indica el estado: verde cargando, amarillo descargando, naranja con batería baja (20% o menos) y rojo en nivel crítico (10% o menos).
