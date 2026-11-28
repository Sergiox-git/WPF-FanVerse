using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FanVerse.Models;
using FanVerse.Services;
using FanVerse.Views;
using System.Linq;

namespace FanVerse
{
    public partial class MainWindow : Window
    {
        private readonly SesionUsuario _sesion;
        private readonly CatalogoService _catalogo = new();
        private readonly ResenasService _resenas = new();

        private Dictionary<string, Contenido> _catalogoCache = new();
        private Dictionary<string, Resena> _misResenas = new();

        // Clave (contenidoId) de la reseña que se está editando. Null = alta nueva.
        private string? _contenidoIdSeleccionado;

        private readonly TmdbService _tmdb = new();

        public MainWindow(SesionUsuario sesion)
        {
            _sesion = sesion;
            InitializeComponent();
            ActualizarMenu();

            Loaded += async (_, _) => await CargarRankingsAsync();
        }

        private void Inicio_Click(object sender, RoutedEventArgs e)
        {
            MainTabs.SelectedIndex = 0;
            ActualizarMenu();
        }
        private async void ActualizarInicio_Click(object sender, RoutedEventArgs e)
        {
            await CargarRankingsAsync();
        }

        private async Task CargarRankingsAsync()
        {
            ActualizarInicioButton.IsEnabled = false;
            EstadoInicioTextBlock.Text = "Cargando rankings de TMDB…";

            try
            {
                var peliculas = _tmdb.ObtenerMejorValoradosAsync("pelicula");
                var series = _tmdb.ObtenerMejorValoradosAsync("serie");

                await Task.WhenAll(peliculas, series);

                PeliculasRankingItems.ItemsSource = (await peliculas).Take(10).ToList();
                SeriesRankingItems.ItemsSource = (await series).Take(10).ToList();
                EstadoInicioTextBlock.Text = "";
            }
            catch (InvalidOperationException ex)
            {
                EstadoInicioTextBlock.Text = ex.Message;
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                EstadoInicioTextBlock.Text = "TMDB rechazó el acceso. Revisa TMDB_READ_TOKEN.";
            }
            catch (Exception ex) when (
                ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                EstadoInicioTextBlock.Text =
                    "No se pudieron cargar los rankings. Pulsa Actualizar rankings para reintentar.";
            }
            finally
            {
                ActualizarInicioButton.IsEnabled = true;
            }
        }

        private async void Catalogo_Click(object sender, RoutedEventArgs e)
        {
            MainTabs.SelectedIndex = 1;
            ActualizarMenu();

            await CargarCatalogoAsync();
        }

        private async Task CargarCatalogoAsync(string? contenidoId = null)
        {
            BtnCatalogo.IsEnabled = false;
            EstadoCatalogoTextBlock.Text = "Cargando catálogo…";

            try
            {
                var contenidos = await _catalogo.ObtenerAsync(_sesion.IdToken);
                CatalogoListBox.ItemsSource = contenidos;

                // Después de un alta, seleccionamos el registro por su ID.
                if (contenidoId is not null)
                {
                    CatalogoListBox.SelectedValue = contenidoId;
                }

                EstadoCatalogoTextBlock.Text = contenidos.Count == 0
                    ? "El catálogo está vacío."
                    : $"Títulos encontrados: {contenidos.Count}";
            }
            catch (InvalidOperationException ex)
            {
                EstadoCatalogoTextBlock.Text = ex.Message;
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                EstadoCatalogoTextBlock.Text =
                    "Firebase denegó la lectura. Revisa la sesión y las reglas del catálogo.";
            }
            catch (HttpRequestException ex)
            {
                EstadoCatalogoTextBlock.Text = ex.StatusCode is { } estado
                    ? $"Firebase respondió con HTTP {(int)estado}."
                    : "No se pudo conectar con Firebase.";
            }
            catch (TaskCanceledException)
            {
                EstadoCatalogoTextBlock.Text =
                    "Firebase tardó demasiado. Vuelve a intentarlo.";
            }
            catch (JsonException)
            {
                EstadoCatalogoTextBlock.Text =
                    "La respuesta de Firebase no tiene el formato esperado.";
            }
            finally
            {
                BtnCatalogo.IsEnabled = true;
            }
        }

        private async void AnadirContenido_Click(object sender, RoutedEventArgs e)
        {
            var ventana = new AltaContenidoWindow(_catalogo, _sesion.IdToken)
            {
                Owner = this
            };

            // El formulario devuelve true cuando Firebase confirma el alta.
            if (ventana.ShowDialog() == true)
            {
                await CargarCatalogoAsync(ventana.ContenidoId);
            }
        }
        private async void EditarContenido_Click(object sender, RoutedEventArgs e)
        {
            if (CatalogoListBox.SelectedItem is not KeyValuePair<string, Contenido> seleccionado)
            {
                EstadoCatalogoTextBlock.Text = "Selecciona una película o serie para editar.";
                return;
            }

            var ventana = new AltaContenidoWindow(
                _catalogo,
                _sesion.IdToken,
                seleccionado.Key,
                seleccionado.Value)
            {
                Owner = this
            };

            if (ventana.ShowDialog() == true)
            {
                await CargarCatalogoAsync(seleccionado.Key);
            }
        }

        private async void EliminarContenido_Click(object sender, RoutedEventArgs e)
        {
            if (CatalogoListBox.SelectedItem is not KeyValuePair<string, Contenido> seleccionado)
            {
                EstadoCatalogoTextBlock.Text = "Selecciona una película o serie para eliminar.";
                return;
            }

            var confirmacion = new ConfirmarEliminacionWindow(seleccionado.Value.Titulo)
            {
                Owner = this
            };

            if (confirmacion.ShowDialog() != true)
            {
                return;
            }

            EliminarContenidoButton.IsEnabled = false;
            EstadoCatalogoTextBlock.Text = "Eliminando contenido…";

            try
            {
                await _catalogo.EliminarAsync(seleccionado.Key, _sesion.IdToken);
                await CargarCatalogoAsync();
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                EstadoCatalogoTextBlock.Text =
                    "Firebase denegó el borrado. Comprueba la sesión y el permiso de editor.";
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                EstadoCatalogoTextBlock.Text =
                    "No se pudo confirmar el borrado. Vuelve a cargar el catálogo para comprobarlo.";
            }
            catch (InvalidOperationException ex)
            {
                EstadoCatalogoTextBlock.Text = ex.Message;
            }
            finally
            {
                EliminarContenidoButton.IsEnabled = true;
            }
        }

        private async void AbrirBusquedaTmdb_Click(object sender, RoutedEventArgs e)
        {
            var ventana = new BuscarTmdbWindow(_catalogo, _sesion.IdToken, soloCatalogo: false)
            {
                Owner = this
            };

            ventana.ShowDialog();

            if (ventana.ContenidoImportadoId is string contenidoId)
            {
                await CargarCatalogoAsync(contenidoId);
            }
        }

        private void AbrirBusquedaCatalogo_Click(object sender, RoutedEventArgs e)
        {
            var ventana = new BuscarTmdbWindow(_catalogo, _sesion.IdToken, soloCatalogo: true)
            {
                Owner = this
            };

            ventana.ShowDialog();
        }



        private async void ImportarFicha_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button boton || boton.DataContext is not ResultadoTmdb resultado)
            {
                return;
            }

            bool desdeCatalogo = MainTabs.SelectedIndex == 1;
            TextBlock estado = desdeCatalogo ? EstadoCatalogoTextBlock : EstadoImportacionInicio;
            boton.Content = "Importando…";
            boton.IsEnabled = false;

            try
            {
                var (contenidoId, creado) =
                    await _catalogo.ImportarTmdbAsync(resultado, _sesion.IdToken);

                if (MainTabs.SelectedIndex == 1)
                {
                    await CargarCatalogoAsync(contenidoId);
                }

                boton.Content = "En catálogo";
                estado.Text = creado
                    ? $"«{resultado.Titulo}» se añadió al catálogo."
                    : $"«{resultado.Titulo}» ya estaba en el catálogo.";
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                boton.Content = "Importar";
                estado.Text = "Firebase rechazó el guardado. Comprueba la sesión y el permiso de editor.";
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                boton.Content = "Reintentar";
                estado.Text = $"No se pudo confirmar el guardado de «{resultado.Titulo}».";
            }
            catch (InvalidOperationException ex)
            {
                boton.Content = "Importar";
                estado.Text = ex.Message;
            }
            finally
            {
                boton.IsEnabled = true;
            }
        }

        private async void Resenas_Click(object sender, RoutedEventArgs e)
        {
            MainTabs.SelectedIndex = 2;
            ActualizarMenu();

            if (_catalogoCache.Count == 0)
            {
                await CargarContenidoParaSelectorAsync();
            }

            await CargarMisResenasAsync();
        }

        private async Task CargarContenidoParaSelectorAsync()
        {
            try
            {
                _catalogoCache = await _catalogo.ObtenerAsync(_sesion.IdToken);
                ContenidoComboBox.ItemsSource = _catalogoCache;
            }
            catch (Exception)
            {
                // La pestaña "Mi catálogo" ya informa de errores de lectura del catálogo.
                // Aquí simplemente dejamos el selector vacío si la carga falla.
            }
        }

        private async void ActualizarResenas_Click(object sender, RoutedEventArgs e)
        {
            await CargarMisResenasAsync();
        }

        private async Task CargarMisResenasAsync()
        {
            BtnActualizarResenas.IsEnabled = false;
            EstadoListaResenasTextBlock.Text = "Cargando tus reseñas…";

            try
            {
                _misResenas = await _resenas.ObtenerTodasAsync(_sesion);
                MisResenasListBox.ItemsSource = _misResenas;
                EstadoListaResenasTextBlock.Text = _misResenas.Count == 0
                    ? "Todavía no tienes reseñas."
                    : $"Reseñas guardadas: {_misResenas.Count}";
            }
            catch (InvalidOperationException ex)
            {
                EstadoListaResenasTextBlock.Text = ex.Message;
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                EstadoListaResenasTextBlock.Text = "Firebase denegó la lectura de tus reseñas.";
            }
            catch (HttpRequestException ex)
            {
                EstadoListaResenasTextBlock.Text = ex.StatusCode is { } estado
                    ? $"Firebase respondió con HTTP {(int)estado}."
                    : "No se pudo conectar con Firebase.";
            }
            catch (TaskCanceledException)
            {
                EstadoListaResenasTextBlock.Text = "Firebase tardó demasiado. Vuelve a intentarlo.";
            }
            finally
            {
                BtnActualizarResenas.IsEnabled = true;
            }
        }

        private void MisResenasListBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (MisResenasListBox.SelectedValue is not string contenidoId
                || !_misResenas.TryGetValue(contenidoId, out Resena? resena))
            {
                return;
            }

            _contenidoIdSeleccionado = contenidoId;
            ContenidoComboBox.IsEnabled = false;
            PuntuacionTextBox.Text = resena.Puntuacion.ToString();
            ComentarioTextBox.Text = resena.Comentario;

            bool contenidoRetirado = !_catalogoCache.ContainsKey(contenidoId);
            EstadoResenaTextBlock.Text = contenidoRetirado
                ? $"Editando reseña de «{resena.TituloAlCrear}» — Contenido retirado."
                : $"Editando reseña de «{resena.TituloAlCrear}».";
        }

        private void NuevaResena_Click(object sender, RoutedEventArgs e)
        {
            LimpiarFormulario();
        }

        private void LimpiarFormulario()
        {
            _contenidoIdSeleccionado = null;
            ContenidoComboBox.IsEnabled = true;
            ContenidoComboBox.SelectedIndex = -1;
            PuntuacionTextBox.Text = string.Empty;
            ComentarioTextBox.Text = string.Empty;
            EstadoResenaTextBlock.Text = string.Empty;
            MisResenasListBox.SelectedIndex = -1;
        }

        private async void GuardarResena_Click(object sender, RoutedEventArgs e)
        {
            string? contenidoId = _contenidoIdSeleccionado ?? ContenidoComboBox.SelectedValue as string;

            if (string.IsNullOrWhiteSpace(contenidoId))
            {
                EstadoResenaTextBlock.Text = "Selecciona un contenido antes de guardar.";
                return;
            }

            if (!int.TryParse(PuntuacionTextBox.Text, out int puntuacion)
                || puntuacion < 1 || puntuacion > 10)
            {
                EstadoResenaTextBlock.Text = "La puntuación debe ser un número entero entre 1 y 10.";
                return;
            }

            string comentario = ComentarioTextBox.Text.Trim();
            if (comentario.Length < 1 || comentario.Length > 2000)
            {
                EstadoResenaTextBlock.Text = "El comentario debe tener entre 1 y 2000 caracteres.";
                return;
            }

            BtnGuardarResena.IsEnabled = false;
            EstadoResenaTextBlock.Text = "Guardando…";

            try
            {
                if (_contenidoIdSeleccionado is null)
                {
                    string tituloAlCrear = _catalogoCache.TryGetValue(contenidoId, out Contenido? contenido)
                        ? contenido.Titulo
                        : contenidoId;

                    var resena = new Resena
                    {
                        Puntuacion = puntuacion,
                        Comentario = comentario,
                        TituloAlCrear = tituloAlCrear,
                        CreadaEn = DateTime.UtcNow.ToString("o"),
                        ActualizadaEn = DateTime.UtcNow.ToString("o")
                    };

                    await _resenas.CrearAsync(_sesion, contenidoId, resena);
                    EstadoResenaTextBlock.Text = "Reseña creada correctamente.";
                }
                else
                {
                    await _resenas.ActualizarAsync(_sesion, contenidoId, puntuacion, comentario);
                    EstadoResenaTextBlock.Text = "Reseña actualizada correctamente.";
                }

                await CargarMisResenasAsync();
            }
            catch (ResenaYaExisteException)
            {
                EstadoResenaTextBlock.Text =
                    "Ya tienes una reseña para este contenido. Selecciónala en la lista para editarla.";
            }
            catch (InvalidOperationException ex)
            {
                EstadoResenaTextBlock.Text = ex.Message;
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                EstadoResenaTextBlock.Text =
                    "Firebase rechazó los datos: revisa la puntuación, el comentario o que el contenido exista.";
            }
            catch (HttpRequestException ex)
            {
                EstadoResenaTextBlock.Text = ex.StatusCode is { } estado
                    ? $"Firebase respondió con HTTP {(int)estado}."
                    : "No se pudo conectar con Firebase.";
            }
            catch (TaskCanceledException)
            {
                EstadoResenaTextBlock.Text = "Firebase tardó demasiado. Vuelve a intentarlo.";
            }
            finally
            {
                BtnGuardarResena.IsEnabled = true;
            }
        }

        private async void EliminarResena_Click(object sender, RoutedEventArgs e)
        {
            if (_contenidoIdSeleccionado is null)
            {
                EstadoResenaTextBlock.Text = "Selecciona una reseña de la lista para eliminarla.";
                return;
            }

            MessageBoxResult confirmacion = MessageBox.Show(
                "¿Seguro que quieres eliminar esta reseña? Esta acción no se puede deshacer.",
                "Confirmar eliminación",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirmacion != MessageBoxResult.Yes)
            {
                return;
            }

            BtnEliminarResena.IsEnabled = false;

            try
            {
                await _resenas.EliminarAsync(_sesion, _contenidoIdSeleccionado);
                EstadoResenaTextBlock.Text = "Reseña eliminada.";
                LimpiarFormulario();
                await CargarMisResenasAsync();
            }
            catch (InvalidOperationException ex)
            {
                EstadoResenaTextBlock.Text = ex.Message;
            }
            catch (HttpRequestException ex) when (
                ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                EstadoResenaTextBlock.Text = "Firebase denegó el borrado.";
            }
            catch (HttpRequestException ex)
            {
                EstadoResenaTextBlock.Text = ex.StatusCode is { } estado
                    ? $"Firebase respondió con HTTP {(int)estado}."
                    : "No se pudo conectar con Firebase.";
            }
            finally
            {
                BtnEliminarResena.IsEnabled = true;
            }
        }

        private void ActualizarMenu()
        {
            BtnInicio.Background = Brushes.Transparent;
            BtnCatalogo.Background = Brushes.Transparent;
            BtnResenas.Background = Brushes.Transparent;

            switch (MainTabs.SelectedIndex)
            {
                case 0:
                    BtnInicio.Background = (Brush)FindResource("RojoBrush");
                    break;
                case 1:
                    BtnCatalogo.Background = (Brush)FindResource("RojoBrush");
                    break;
                case 2:
                    BtnResenas.Background = (Brush)FindResource("RojoBrush");
                    break;
            }
        }


        private void Creditos_Click(object sender, RoutedEventArgs e)
        {
            var ventana = new CreditosWindow
            {
                Owner = this
            };

            ventana.ShowDialog();
        }
    }
}
