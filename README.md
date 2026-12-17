# ProcMaze Lab · Interfaz WPF para el proyecto de RL con Procgen

Aplicación de escritorio para Windows, con aspecto de menú de videojuego, que sirve de **laboratorio de pruebas** para el proyecto final de *Introducción a la Inteligencia Artificial* (Grado en Ciencia de Datos e IA, UMH): agentes de aprendizaje por refuerzo (DQN y PPO) en los juegos de [Procgen](https://github.com/openai/procgen), sobre todo **maze**.

La interfaz está hecha en **C# / WPF (.NET 10)** con el patrón **MVVM**. El trabajo de verdad (los juegos, los agentes y las gráficas) lo hacen **scripts de Python** que la app lanza en segundo plano usando el entorno virtual del [proyecto de Python](https://github.com/AdrianColomoMoragues/proyecto-rl-procgen). La app **no modifica el código** de ese proyecto: solo lee sus modelos y resultados.

> **Versión preliminar (entrega del 18/12/2026).** Todo lo que se describe abajo funciona, salvo **entrenar desde la app** (ver [Limitaciones](#limitaciones-conocidas)).

---

## Índice

1. [Qué se puede hacer](#qué-se-puede-hacer)
2. [Requisitos](#requisitos)
3. [Instalación](#instalación)
   - [Opción A: versión compilada (sin Visual Studio)](#opción-a-versión-compilada-sin-visual-studio)
   - [Opción B: desde el código (para desarrollar)](#opción-b-desde-el-código-para-desarrollar)
   - [Generar una versión nueva (instalador y .zip)](#generar-una-versión-nueva-instalador-y-zip)
4. [Cómo encuentra la app el proyecto de Python](#cómo-encuentra-la-app-el-proyecto-de-python)
5. [Uso de cada pantalla](#uso-de-cada-pantalla)
6. [Dónde se guarda cada cosa](#dónde-se-guarda-cada-cosa)
7. [Estructura del código](#estructura-del-código)
8. [Limitaciones conocidas](#limitaciones-conocidas)
9. [Solución de problemas](#solución-de-problemas)
10. [Créditos y licencias](#créditos-y-licencias)

---

## Qué se puede hacer

| Pantalla | Para qué sirve |
|---|---|
| **Jugar** | Jugar tú a cualquiera de los 16 juegos de Procgen dentro de la ventana, con el teclado. |
| **Test** | Ver jugar a un modelo entrenado y entender cómo decide: lo que «piensa» (Q-valores o probabilidades), lo que ve la red (64×64), el valor V(s), lo seguro que está, el historial de acciones, un marcador y la tabla de episodios. Permite grabar el test en **GIF**. |
| **Resultados** | Gráficas como las de la memoria: curvas de aprendizaje, generalización (niveles de entrenamiento frente a niveles nuevos), barridos y tabla resumen. Se pueden guardar en PNG o PDF. |
| **Entrenar** | Configurar un entrenamiento (método, juego, niveles, pasos, semillas, hiperparámetros, barrido) y seguirlo en la pestaña *En marcha*. **De momento no funciona en Windows.** |
| **Ajustes** | Elegir el `python.exe` y la carpeta del proyecto de Python, y **comprobar el entorno** (Python, Procgen, PyTorch, GPU...). |

Además: sonidos, frases aleatorias en el menú, pantalla completa con **F11**, transiciones entre pantallas, y las opciones de cada pantalla se recuerdan al cerrar la app.

---

## Requisitos

### Para la aplicación

- **Windows 10 u 11 de 64 bits** (WPF solo funciona en Windows).
- **Para usarla** con la versión compilada (instalador o `.zip`): nada más, porque lleva .NET incluido.
- **Para compilarla o modificarla:** **Visual Studio 2026 Community** (o posterior) con la carga de trabajo **«Desarrollo de escritorio de .NET»**, que incluye el SDK de **.NET 10**. También se puede compilar sin Visual Studio, solo con el [SDK de .NET 10](https://dotnet.microsoft.com/download).

### Para la parte de Python (obligatorio)

La app necesita el **proyecto de Python del trabajo**, [`proyecto-rl-procgen`](https://github.com/AdrianColomoMoragues/proyecto-rl-procgen), descargado y con su entorno virtual creado, porque de ahí saca los agentes, los entornos y los modelos entrenados:

- **Python 3.10.** Procgen 0.10.7 no tiene versiones para Python más nuevos.
- Un entorno virtual `.venv` dentro del proyecto con sus dependencias: `procgen 0.10.7`, `gym 0.26.2`, `gym3`, `gymnasium 1.4.0`, `numpy 1.26.4`, `pyyaml`, `matplotlib`, `pandas`, `imageio` (que instala `Pillow`) y **PyTorch 2.11**, con CUDA si tienes una GPU NVIDIA.
- **La ruta del proyecto no puede tener tildes ni caracteres especiales**: Procgen no carga sus imágenes si la tiene.

Del proyecto de Python, la app usa estas carpetas:

```
proyecto-rl-procgen/
├── .venv/              ← su python.exe es el que lanza la app
├── envs/               ← entornos (Procgen-v0, wrapper, entorno vectorizado)
├── agents/             ← DQNAgent y PPOAgent (Test los carga para jugar)
├── utils/              ← guardado de resultados (para entrenar)
└── results/            ← modelos y resultados de cada entrenamiento
    └── <experimento>/<fecha-hora>/
        ├── config.json        ← configuración: la app lee el algoritmo, la red, el juego y los niveles
        ├── train.csv, eval.csv, updates.csv, summary.json, sweep.csv  ← Resultados
        └── models/<algoritmo>_seed<n>.pt                             ← Test
```

---

## Instalación

### 1. Preparar el proyecto de Python

Si ya entrenáis con él, este paso ya está hecho. Si no, desde una terminal:

```powershell
cd C:\proyectos
git clone https://github.com/AdrianColomoMoragues/proyecto-rl-procgen.git
cd proyecto-rl-procgen
py -3.10 -m venv .venv
.venv\Scripts\activate
pip install -r requirements.txt
# PyTorch con CUDA 12.8 (GPU NVIDIA serie 50); sin GPU basta con: pip install torch==2.11.0
pip install torch==2.11.0 --index-url https://download.pytorch.org/whl/cu128
```

Para que la app lo encuentre sin configurar nada, déjalo en **`C:\proyectos\proyecto-rl-procgen`**. Si está en otra carpeta, se cambia en **Ajustes** (ver el siguiente apartado).

### 2. Instalar la aplicación

Hay dos formas. Si solo vas a usarla, la **opción A** es la más rápida.

#### Opción A: versión compilada (sin Visual Studio)

En [GitHub → Releases](https://github.com/AdrianColomoMoragues/procmaze-lab/releases) descarga la última versión. Hay dos archivos, elige uno:

- **`ProcMazeLab-<versión>-instalador.exe`** (recomendado): ábrelo y sigue los pasos. Se instala solo para tu usuario, sin permisos de administrador, en `%LocalAppData%\Programs\ProcMaze Lab`, y crea un acceso directo en el menú Inicio (y en el escritorio, si lo marcas). Se desinstala desde *Configuración → Aplicaciones*.
- **`ProcMazeLab-<versión>-win-x64.zip`** (portable): descomprímelo en una carpeta tuya (por ejemplo `C:\proyectos\ProcMazeLab`) y abre `Aplicacion_WPF.exe`. No lo descomprimas en *Archivos de programa*: la app guarda su `config.json` junto al `.exe` y ahí no tendría permiso.

Las dos versiones llevan .NET incluido: no hace falta instalar nada más que el proyecto de Python del paso 1.

> La primera vez, Windows puede mostrar «Windows protegió su PC» porque la app no está firmada digitalmente. Pulsa **Más información → Ejecutar de todas formas**.

Después, sigue en el [paso 3](#3-comprobar-que-todo-está-bien).

#### Opción B: desde el código (para desarrollar)

Descarga el repositorio:

```powershell
cd C:\proyectos
git clone https://github.com/AdrianColomoMoragues/procmaze-lab.git Aplicacion_WPF
```

Abre **`Aplicacion_WPF.slnx`** con Visual Studio.

#### Compilar y ejecutar

En Visual Studio, pulsa **F5** (o *Depurar → Iniciar depuración*).

Sin Visual Studio, desde la carpeta del repositorio:

```powershell
dotnet run --project Aplicacion_WPF
```

Al compilar, los scripts de `Backend/` y los sonidos se copian junto al ejecutable (`Aplicacion_WPF\bin\Debug\net10.0-windows\`).

### 3. Comprobar que todo está bien

Abre **Ajustes → Comprobar entorno**. Cada comprobación sale con **✓** (correcto), **!** (aviso: funciona, pero con limitaciones; por ejemplo, sin GPU) o **✗** (error). Si todo está en ✓, la app puede jugar, probar modelos y generar gráficas.

### Generar una versión nueva (instalador y .zip)

Para quien mantiene la app y quiere publicar una versión en GitHub → Releases.

1. *(Opcional, solo para el instalador `.exe`)* Instala [Inno Setup](https://jrsoftware.org/isdl.php) (versión 6 o 7), que es gratuito.
2. Desde la carpeta del repositorio, en PowerShell:

   ```powershell
   .\publicar.ps1 -Version 0.1.0
   ```

   Si PowerShell no deja ejecutar scripts: `powershell -ExecutionPolicy Bypass -File .\publicar.ps1 -Version 0.1.0`

3. El script deja en la carpeta `publicacion\` (que no se sube al repositorio):
   - `ProcMazeLab\`: la app publicada, con `Aplicacion_WPF.exe`, `Backend\`, `Sonidos\` y el README.
   - `ProcMazeLab-0.1.0-win-x64.zip`: la versión portable.
   - `ProcMazeLab-0.1.0-instalador.exe`: el instalador, solo si Inno Setup está instalado.
4. En GitHub: **Releases → Draft a new release**. Crea la etiqueta `v0.1.0`, escribe las novedades y adjunta el `.zip` y el instalador.

Archivos que intervienen:

| Archivo | Qué hace |
|---|---|
| `Aplicacion_WPF/Properties/PublishProfiles/Windows-x64.pubxml` | Perfil de publicación: Windows x64, .NET incluido, un solo `.exe`. También se usa desde Visual Studio (clic derecho en el proyecto → **Publicar**). |
| `publicar.ps1` | Publica, crea el `.zip` y, si puede, el instalador. |
| `instalador/ProcMazeLab.iss` | Script de Inno Setup: instalación por usuario, accesos directos y desinstalación. |

---

## Cómo encuentra la app el proyecto de Python

La app guarda dos rutas en un **`config.json` junto al ejecutable** (con el instalador, en `%LocalAppData%\Programs\ProcMaze Lab\`; compilando, en `bin\Debug\net10.0-windows\`). Se crea solo la primera vez, con estos valores por defecto:

```json
{
  "RutaPython": "C:\\proyectos\\proyecto-rl-procgen\\.venv\\Scripts\\python.exe",
  "CarpetaProyecto": "C:\\proyectos\\proyecto-rl-procgen"
}
```

- **`RutaPython`**: el `python.exe` con el que se lanzan los scripts. Tiene que ser el del `.venv` del proyecto, que es el que tiene Procgen y PyTorch.
- **`CarpetaProyecto`**: se usa como **directorio de trabajo** de los scripts, para que puedan hacer `import envs` y `import agents`. Además, de su carpeta `results/` salen los modelos de **Test** y las ejecuciones de **Resultados**.

Para cambiarlas no hace falta editar el archivo: en **Ajustes** hay un botón **Examinar** para cada ruta, y **Guardar**. Al guardar, Test, Resultados y Entrenar vuelven a buscar modelos sin reiniciar la app. Si eliges una carpeta de proyecto que tiene `.venv`, la app propone su `python.exe` automáticamente.

### Cómo se comunican la app y Python

Cada pantalla lanza un script de `Backend/` como proceso aparte:

- **La app envía órdenes a Python** como líneas de texto por la entrada estándar: teclas pulsadas, opciones, `salir`.
- **Python devuelve a la app** mensajes binarios por la salida estándar: fotogramas del juego, la observación de 64×64 y eventos en JSON (pasos, decisiones del agente, fin de episodio...).

El formato está documentado en `Backend/protocolo.py`.

| Script | Lo usa | Qué hace |
|---|---|---|
| `procgen_juego.py` | Jugar | Juego interactivo de Procgen; recibe teclas y devuelve imágenes. |
| `procgen_test.py` | Test | Carga un modelo `.pt`, juega episodios y explica cada decisión. |
| `grabador_gif.py` | Test | Graba el test en GIF (lo usa `procgen_test.py --grabar`). |
| `graficas.py` | Resultados | Gráficas con matplotlib en el estilo de la memoria. |
| `comprobar_entorno.py` | Ajustes | Revisa Python, librerías, GPU y carpetas. |
| `entrenar.py` | Entrenar | Entrena como `maze_dqn_train.py` y `maze_ppo_train.py`, con progreso en directo (ver [Limitaciones](#limitaciones-conocidas)). |
| `protocolo.py` | Todos | Formato de los mensajes entre WPF y Python. |

---

## Uso de cada pantalla

### Jugar

1. Elige un juego de la lista (16 juegos de Procgen), la dificultad y, si quieres, un **nivel fijo** (semilla).
2. Pulsa **Jugar**. El juego aparece dentro de la ventana.
3. Controles: **flechas** para moverte; **Q, W, E, A, S, D** son las acciones especiales de algunos juegos (por ejemplo, disparar). Haz clic en el juego si deja de responder al teclado.

### Test

En la pestaña **Ver jugar**:

1. Elige el **juego** y un **modelo entrenado**. La lista muestra los `.pt` de `results/` con su experimento, fecha y semilla, y debajo una descripción (algoritmo, red, niveles con los que se entrenó).
2. Elige **en qué niveles** probarlo:
   - **Entrenamiento:** los niveles con los que aprendió.
   - **Test:** niveles nuevos, para medir si generaliza.
   - **Nivel concreto:** una semilla fija.
3. Elige la **política**:
   - En **DQN**: voraz (siempre la acción de mayor Q) o ε-greedy.
   - En **PPO**: sortear con π o la acción más probable.
4. Ajusta el número de **episodios** y la **velocidad**, y pulsa **Probar**.

En el recuadro **Mostrar** activas solo los paneles que quieras ver:

- **Lo que piensa:** barras de los Q-valores (DQN) o de las probabilidades (PPO) de cada acción.
- **Lo que ve la red:** la imagen de 64×64 que recibe la red.
- **Gráfica del valor:** cómo cambia V(s) a lo largo del episodio.
- **Seguridad de la decisión:** lo seguro que está el agente de su acción. Con **Frenar en las dudas**, la partida se ralentiza cuando duda.
- **Historial:** las últimas acciones, los choques contra la pared y las vueltas atrás.

Debajo del juego hay un **marcador** (episodio, pasos, recompensa, racha) y una **tabla con cada episodio**. Si eliges una fila y pulsas **Repetir nivel**, vuelve a jugar ese laberinto.

**Grabar GIF:** marca la casilla antes de pulsar Probar. Cada test crea una carpeta con la fecha y la hora que contiene:

- `todos_los_episodios.gif`
- un GIF por episodio, por ejemplo `episodio_03_nivel_4821_llega.gif`
- `info.json`, con el modelo, las opciones y los resultados

Cada fotograma lleva arriba a la derecha el episodio, el nivel, el paso y la recompensa. Con **Carpeta…** eliges dónde se guardan, y con **Abrir carpeta** la abres en el Explorador, también durante el test. Si detienes el test a mitad, se guarda lo grabado hasta ese momento.

### Resultados

1. Elige el **tipo de gráfico**:
   - **Curva de aprendizaje:** éxito o recompensa frente a los pasos de entrenamiento.
   - **Generalización:** éxito en los niveles de entrenamiento frente a niveles nuevos.
   - **Barrido:** resultado según el valor de un hiperparámetro.
   - **Tabla resumen.**
2. Filtra por algoritmo y marca las **ejecuciones** que quieres comparar (botones **Todas**, **Ninguna** y **Recargar**).
3. Ajusta la métrica, el eje X, el suavizado (tramos de episodios), la política y la **línea del agente aleatorio** según el tipo, y pulsa **Generar**.
4. **Guardar** exporta la gráfica en PNG o PDF.

Las gráficas usan el mismo estilo y los mismos colores que las de la memoria (`plot_memoria.py`).

### Entrenar

En **Configurar** se eligen:

- el método (DQN o PPO);
- empezar de cero o **continuar un modelo existente**;
- el nombre del experimento, el juego y la dificultad;
- los niveles (o **∞**, niveles ilimitados), los pasos, los entornos en paralelo (PPO), las semillas y los episodios de evaluación;
- un **barrido** opcional de un hiperparámetro.

A la derecha están todos los hiperparámetros del método, cada uno con una explicación breve. Sus valores iniciales son los de los YAML del proyecto.

La pestaña **En marcha** muestra el progreso en directo: pasos, velocidad, tiempo restante, éxito en los últimos 100 episodios, la curva de éxito, las evaluaciones y un registro.

> **Ahora mismo no funciona en Windows** (ver [Limitaciones](#limitaciones-conocidas)). Para entrenar, usa la terminal del proyecto de Python, con `python maze_dqn_train.py <config.yaml>` o `python maze_ppo_train.py <config.yaml>`. Los modelos que entrenes así aparecen solos en Test y en Resultados.

### Ajustes

- **Entorno de Python:** rutas de `python.exe` y de la carpeta del proyecto, con los botones **Examinar**, **Guardar**, **Deshacer** y **Por defecto**.
- **Comprobar entorno:** revisa las rutas que haya escritas, aunque no estén guardadas. Comprueba:
  - la versión de Python;
  - la carpeta del proyecto;
  - NumPy, Gym, Gymnasium y Procgen, y que Procgen arranca un laberinto;
  - que `import envs` funciona;
  - PyTorch y la GPU;
  - Matplotlib, Pandas y Pillow;
  - cuántos modelos hay en `results/`.
- **Opciones recordadas:** dónde se guardan, con un botón para abrir la carpeta.

### Atajos

| Tecla | Acción |
|---|---|
| **F11** | Pantalla completa (otra vez para salir) |
| **Esc** | Salir de la pantalla completa |
| Clic en la frase amarilla del menú | Otra frase aleatoria |

---

## Dónde se guarda cada cosa

| Qué | Dónde |
|---|---|
| Rutas de Python y del proyecto | `config.json` junto al `.exe`: `%LocalAppData%\Programs\ProcMaze Lab\` si usas el instalador, la carpeta del `.zip` si usas la portable, o `Aplicacion_WPF\bin\Debug\net10.0-windows\` si la compilas |
| Opciones recordadas de cada pantalla (juego, modelo, casillas, sonido...) | `%AppData%\ProcMaze Lab\preferencias.json` |
| Grabaciones en GIF de Test (por defecto) | `Documentos\ProcMaze Lab\Grabaciones\<fecha-hora>\` |
| Configuraciones de los entrenamientos lanzados desde la app | `%AppData%\ProcMaze Lab\entrenamientos\` |
| Modelos y resultados de los entrenamientos | `results\` del proyecto de Python (como con los scripts de siempre) |

Ni las preferencias ni la configuración se guardan en la carpeta del repositorio, así que no se suben a GitHub.

---

## Estructura del código

```
Aplicacion_WPF/
├── Aplicacion_WPF.slnx          Solución de Visual Studio
└── Aplicacion_WPF/
    ├── App.xaml(.cs)            Arranque, estilos globales y sonido de clic
    ├── MainWindow.xaml(.cs)     Ventana principal: menú izquierdo, pantalla actual, F11, guardar al cerrar
    ├── Core/                    Base de MVVM: ViewModelBase, RelayCommand, conversores, hilo de la interfaz
    ├── Models/                  Datos: juegos, modelos entrenados, ejecuciones, eventos, parámetros, preferencias
    ├── Services/                Python (procesos y sesiones), modelos, resultados, diálogos y sonidos
    ├── ViewModels/              Lógica de cada pantalla (Jugar, Test, Resultados, Entrenar, Ajustes...)
    ├── Views/                   Vistas XAML de cada pantalla
    ├── Tema/Estilos.xaml        Aspecto tipo videojuego: botones, listas, casillas, barras, pestañas
    ├── Backend/                 Scripts de Python que lanza la app (ver tabla anterior)
    ├── Fonts/                   Press Start 2P y Pixelify Sans (licencia OFL)
    ├── Imagenes/                Icono y textura del fondo
    └── Sonidos/                 Clic, éxito y fallo
```

**MVVM:** cada pantalla tiene su *View* (XAML, solo aspecto) y su *ViewModel* (lógica y estado), unidos por *bindings*. `MainWindow.xaml` decide qué vista mostrar según el ViewModel activo (`DataTemplate`). Los ViewModels no lanzan Python directamente: lo hacen a través de los servicios (`IServicioPython`, `IServicioModelos`...), que reciben en el constructor.

---

## Limitaciones conocidas

- **Entrenar desde la app se bloquea en Windows.** El entrenamiento empieza (crea su carpeta en `results/`), pero se queda parado antes de guardar `config.json`. Por eso la pantalla muestra un aviso naranja.
  - *Causa:* `entrenar.py` empieza a escuchar las órdenes de la app (un hilo que lee la entrada estándar) antes de llamar a `save_config()`. Esa función lanza `git` para guardar el commit, y en Windows crear un proceso mientras otro hilo lee la entrada estándar puede bloquear Python.
  - *Arreglo previsto:* empezar a escuchar a la app después de `save_config()`.
  - *Mientras tanto:* entrena desde la terminal. Si lo pruebas desde la app, revisa en el Administrador de tareas que no quede un `python.exe` colgado, y borra la carpeta vacía que se crea en `results/`.
- **Pestañas planeadas pero aún no hechas:**
  - En Test: banco de pruebas, pruebas de estrés, explorador de niveles, duelo y cuaderno de laboratorio.
  - En Entrenar: cola e historial.
- **Solo Windows**, por WPF. Los scripts de `Backend/` funcionan también en Linux.

---

## Solución de problemas

| Problema | Qué hacer |
|---|---|
| «No se encuentra Python» o no pasa nada al pulsar Jugar o Probar | **Ajustes → Comprobar entorno.** Lo más habitual es que `python.exe` no sea el del `.venv` o que la carpeta del proyecto sea otra. |
| Test no muestra ningún modelo | La carpeta del proyecto debe tener `results/<experimento>/<fecha>/models/*.pt` y el `config.json` de esa ejecución. Comprueba también que el juego elegido es el del modelo. |
| Procgen falla al cargar o se ve en negro | La ruta del proyecto tiene tildes o caracteres especiales. Muévelo, por ejemplo a `C:\proyectos\`. |
| Va muy lento o PyTorch sale con aviso «sin GPU» | Instala PyTorch con CUDA (ver la instalación). Sin GPU funciona, pero más despacio. |
| Error al arrancar la app | Compila de nuevo (**Compilar → Recompilar solución**) y mira la ventana *Salida* de Visual Studio. |
| Las gráficas no se generan | Comprueba en Ajustes que Matplotlib y Pandas están en ✓. |

---

## Créditos y licencias

- **Proyecto:** trabajo final de *Introducción a la Inteligencia Artificial*, Grado en Ciencia de Datos e Inteligencia Artificial, Universidad Miguel Hernández, curso 2026/27.
- **Procgen Benchmark:** Cobbe, K., Hesse, C., Hilton, J. y Schulman, J. (2019). *Leveraging Procedural Generation to Benchmark Reinforcement Learning.* [github.com/openai/procgen](https://github.com/openai/procgen)
- **Fuentes:** [Press Start 2P](https://fonts.google.com/specimen/Press+Start+2P) (CodeMan38) y [Pixelify Sans](https://fonts.google.com/specimen/Pixelify+Sans) (Stefie Justprince), con licencia **SIL Open Font License 1.1**. Los textos de las licencias están en `Aplicacion_WPF/Fonts/`.
- **Icono, textura del fondo y sonidos:** creación propia para este proyecto.
- El estilo visual está inspirado en los menús de los videojuegos de bloques, pero no usa ningún recurso de ningún juego comercial.
