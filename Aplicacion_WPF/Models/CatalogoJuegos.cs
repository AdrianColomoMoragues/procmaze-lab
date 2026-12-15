using System.Collections.Generic;

namespace Aplicacion_WPF.Models
{
    /// <summary>
    /// Los 16 juegos de Procgen.
    /// </summary>
    public static class CatalogoJuegos
    {
        public static IReadOnlyList<JuegoProcgen> Todos { get; } = new List<JuegoProcgen>
        {
            new("bigfish",   "Big Fish",  "Come peces más pequeños que tú para crecer y evita los más grandes."),
            new("bossfight", "Boss Fight","Derrota al jefe esquivando sus proyectiles y atacando cuando baja el escudo."),
            new("caveflyer", "Cave Flyer","Pilota una nave por una cueva, destruye objetivos y llega a la salida."),
            new("chaser",    "Chaser",    "Recoge todas las orbes del laberinto huyendo de los enemigos, al estilo Pac-Man."),
            new("climber",   "Climber",   "Sube por plataformas recogiendo estrellas y evitando enemigos."),
            new("coinrun",   "CoinRun",   "Llega a la moneda del final del nivel esquivando obstáculos y enemigos."),
            new("dodgeball", "Dodgeball", "Esquiva las pelotas, elimina a los enemigos y sal por la puerta."),
            new("fruitbot",  "FruitBot",  "Recoge la fruta y evita los demás objetos mientras avanzas."),
            new("heist",     "Heist",     "Consigue las llaves de colores para abrir las cerraduras y robar la gema."),
            new("jumper",    "Jumper",    "Un conejo con doble salto busca la zanahoria con ayuda de una brújula."),
            new("leaper",    "Leaper",    "Cruza carreteras y ríos sin que te atropellen, al estilo Frogger."),
            new("maze",      "Maze",      "Encuentra el queso en un laberinto generado proceduralmente."),
            new("miner",     "Miner",     "Excava, recoge diamantes y evita las rocas que caen, al estilo Boulder Dash."),
            new("ninja",     "Ninja",     "Salta entre plataformas cargando el salto y esquiva bombas hasta el champiñón."),
            new("plunder",   "Plunder",   "Hunde barcos enemigos sin dar a los aliados antes de que se acabe el tiempo."),
            new("starpilot", "StarPilot", "Shooter lateral: destruye a los enemigos y esquiva sus disparos."),
        };
    }
}
