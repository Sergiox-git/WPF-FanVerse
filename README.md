# FanVerse



Aplicación de escritorio para Windows desarrollada con C# y WPF como proyecto de 2.º de DAM. Usa Firebase Authentication para el inicio de sesión, Firebase Realtime Database para guardar el catálogo y TMDB para buscar e importar películas y series.



## Arranque en Windows



Instala el SDK de .NET 10. Desde la carpeta que contiene `FanVerse.csproj`, configura estas variables en PowerShell:



```powershell

$env:FIREBASE\_API\_KEY = "CLAVE\_WEB\_DE\_FIREBASE"

$env:FIREBASE\_DB\_URL = "URL\_BASE\_DE\_REALTIME\_DATABASE"

$env:TMDB\_READ\_TOKEN = "API\_READ\_ACCESS\_TOKEN\_DE\_TMDB"



dotnet build .\\FanVerse.csproj

dotnet run --project .\\FanVerse.csproj --no-build

```



Usa la URL de Realtime Database sin `/catalogo.json`. Define las variables y arranca la aplicación en la misma terminal. Los valores reales se configuran en cada equipo.



## Probar el catálogo



1\. Inicia sesión con una cuenta de pruebas. Las cuentas autenticadas pueden leer el catálogo. Para escribir, el UID de la cuenta debe existir en `/editores/{uid}` con el valor booleano `true`.

2\. Abre \*\*Mi catálogo\*\*, añade una película ficticia y comprueba que aparece en la lista. Edita el título, verifica en Firebase que el ID se conserva y elimina ese registro de prueba.

3\. En \*\*Buscar en TMDB\*\*, importa una película y una serie. Comprueba que se guardan con `origen: "tmdb"`. Edita el título de una y repite la importación. FanVerse debe seleccionar el registro existente y conservar el título editado.

4\. Abre \*\*Créditos\*\* para ver el logo y el aviso de TMDB.



Las reseñas se vinculan al `contenidoId` de Firebase. El título es el texto que se muestra en la interfaz.


## Módulo de reseñas privadas (Sergio)

### Modelo de datos

```
/usuarios/{uid}/resenas/{contenidoId}
  puntuacion: entero, 1-10
  comentario: texto, 1-2000 caracteres
  tituloAlCrear: título del contenido en el momento de crear la reseña
  creadaEn / actualizadaEn: fechas ISO 8601
```

Una reseña por usuario y contenido (clave = `contenidoId`, nunca el título ni un índice de lista). Si el contenido se retira del catálogo, la reseña se conserva con su `tituloAlCrear` y se marca como "Contenido retirado" en la interfaz; sigue siendo editable y eliminable por su autor, pero no se pueden dar de alta reseñas nuevas para contenido que no exista en `/catalogo`.

### Reglas de Realtime Database

```json
{
  "rules": {
    ".read": false,
    ".write": false,
    "catalogo": {
      ".read": "auth != null",
      "$contenidoId": {
        ".write": "auth != null && root.child('editores').child(auth.uid).val() === true",
        ".validate": "newData.hasChildren(['titulo', 'tipo', 'sinopsis']) && (newData.child('origen').exists() || (data.exists() && !data.child('origen').exists()))",
        "titulo": {
          ".validate": "newData.isString() && newData.val().length > 0 && newData.val().length <= 200"
        },
        "tipo": {
          ".validate": "newData.val() === 'pelicula' || newData.val() === 'serie'"
        },
        "sinopsis": {
          ".validate": "newData.isString() && newData.val().length <= 10000"
        },
        "origen": {
          ".validate": "newData.val() === 'manual' || newData.val() === 'tmdb'"
        }
      }
    },
    "usuarios": {
      "$uid": {
        "resenas": {
          ".read": "auth != null && auth.uid === $uid",
          ".write": "auth != null && auth.uid === $uid",
          "$contenidoId": {
            ".validate": "newData.hasChildren(['puntuacion', 'comentario', 'tituloAlCrear']) && (data.exists() || root.child('catalogo').child($contenidoId).exists())",
            "puntuacion": {
              ".validate": "newData.isNumber() && newData.val() >= 1 && newData.val() <= 10 && newData.val() % 1 === 0"
            },
            "comentario": {
              ".validate": "newData.isString() && newData.val().length >= 1 && newData.val().length <= 2000"
            },
            "tituloAlCrear": {
              ".validate": "newData.isString() && newData.val().length > 0"
            }
          }
        }
      }
    }
  }
}
```

La condición `data.exists() || root.child('catalogo').child($contenidoId).exists()` exige que el contenido exista **solo al dar de alta** una reseña nueva; una reseña ya existente puede seguir editándose aunque su contenido se retire después.

### Datos ficticios usados en las pruebas

- `catalogo/demo_010` — "Horizonte de cristal" (serie, origen manual).
- Varios `catalogo/tmdb_movie_...` importados por Raúl desde TMDB.
- Dos cuentas de prueba en Firebase Authentication, para validar el aislamiento entre usuarios.

### Evidencias de prueba (Postman + app)

| Operación | Resultado |
|---|---|
| Alta (`PUT` con `If-Match: null_etag`) | `200 OK` |
| Segundo alta sobre el mismo contenido | `412 Precondition Failed` (no sobrescribe) |
| Lectura (`GET` lista y registro) | `200 OK` |
| Edición parcial (`PATCH`) | `200 OK`, conserva `tituloAlCrear`/`creadaEn` |
| Eliminación (`DELETE`) | `200 OK` |
| Puntuación fuera de rango / decimal | `401 Permission denied` (regla de validación) |
| Comentario vacío | `401 Permission denied` |
| Alta sobre contenido inexistente | `401 Permission denied` |
| Lectura cruzada entre cuentas | `401 Permission denied` |
| Edición/borrado tras retirar el contenido | `200 OK` (con aviso "Contenido retirado" en la UI) |
| Alta nueva sobre contenido ya retirado | `401 Permission denied` |

## Pestaña "Mis reseñas"

Formulario (selector de contenido, puntuación, comentario, botones Nuevo/Guardar/Eliminar) y lista de reseñas del usuario autenticado. Seleccionar una reseña de la lista la carga en el formulario para editarla (bloqueando el selector de contenido); "Nuevo" limpia el formulario para dar de alta una distinta. Los estados de carga, vacío, error y confirmación siguen el mismo patrón que la pestaña "Mi catálogo".