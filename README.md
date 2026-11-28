<p align="center">
  <picture>
    <source media="(prefers-color-scheme: light)" srcset="./Assets/Images/logo.png">
    <img src="./Assets/Images/logo_blanco.png" alt="FanVerse" width="650">
  </picture>
</p>

# FanVerse

FanVerse es una aplicación de escritorio para descubrir películas y series, mantener un catálogo compartido y guardar opiniones privadas. La desarrollamos con **C# y WPF sobre .NET 10** para el módulo de **Desarrollo de Interfaces de 2.º de DAM**.

## Qué puedes hacer

| Módulo | Funcionalidad |
| --- | --- |
| **Acceso** | Crear una cuenta, iniciar sesión con correo y contraseña y volver a la pantalla de acceso al cerrar sesión. Firebase Authentication identifica a cada usuario. |
| **Catálogo** | Consultar y buscar películas y series guardadas. Las cuentas editoras pueden añadir títulos manualmente o desde TMDB, editar sus datos y eliminarlos. |
| **Mis reseñas** | Crear, consultar, editar y eliminar una reseña propia por título, con puntuación del 1 al 10 y comentario. Desde el catálogo, **Ver mi reseña** abre la valoración asociada si ya existe. |

## Firebase y privacidad

Firebase Realtime Database guarda el catálogo en `/catalogo/{contenidoId}` y las reseñas en `/usuarios/{uid}/resenas/{contenidoId}`. Las reglas permiten leer el catálogo a las cuentas autenticadas y reservan las escrituras a los editores. Cada usuario solo puede acceder a las reseñas de su propio UID.

La aplicación enlaza la reseña con el identificador estable del contenido. Si cambia el título de una película, su reseña sigue vinculada. Si se retira del catálogo, el autor conserva su reseña con el título histórico y el aviso **Contenido retirado**.

## Conexión con TMDB

`TmdbService` consulta la API de The Movie Database para cargar rankings y buscar películas y series en español. Se autentica con `TMDB_READ_TOKEN`. Al importar un resultado, FanVerse guarda sus datos en Firebase y usa una clave basada en el tipo y el ID de TMDB para evitar duplicados y conservar las ediciones locales.

> This product uses the TMDB API but is not endorsed or certified by TMDB.

## Estructura

| Ruta | Contenido |
| --- | --- |
| `MainWindow.xaml` | Ventana principal con Inicio, Mi catálogo y Mis reseñas. |
| `Views/` | Login, registro, formularios y diálogos. |
| `Models/` | Contenido, reseña, sesión y resultados de TMDB. |
| `Services/` | Acceso a Firebase y consultas a TMDB por HTTP. |
| `Styles/` y `Assets/Images/` | Estilos compartidos y recursos gráficos. |

## Arranque rápido

Con Windows, el SDK de .NET 10 y conexión a internet, configura en PowerShell las variables `FIREBASE_API_KEY`, `FIREBASE_DB_URL` y `TMDB_READ_TOKEN`. Desde la carpeta que contiene `FanVerse.csproj`, ejecuta:

```powershell
dotnet run --project .\FanVerse.csproj --no-launch-profile
```

## Bitácora

1. **Base común.** Ventana principal, inicio de sesión y primera lectura autenticada del catálogo.
2. **Catálogo y reseñas.** Raúl desarrolló el CRUD del catálogo y la importación de TMDB. Sergio desarrolló el CRUD de reseñas privadas.
3. **Integración.** Unimos los dos módulos, añadimos el acceso directo a la reseña desde su ficha y ajustamos el marco de la ventana al maximizar.

**Raúl Valiente Sánchez · Sergio González Quintana**
