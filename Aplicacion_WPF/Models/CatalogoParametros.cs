using System.Collections.Generic;

namespace Aplicacion_WPF.Models
{
    public enum TipoParametro
    {
        Numero,     // se escribe en un cuadro de texto
        Booleano,   // casilla sí/no
        Opciones    // desplegable
    }

    /// <summary>
    /// Un hiperparámetro de un agente.
    /// Clave: nombre en params del YAML y en el agente de Python (p. ej. "learning_rate").
    /// ValorInicial: el que se usó en los configs del proyecto.
    /// </summary>
    public record DefinicionParametro(
        string Clave,
        string Nombre,
        string Descripcion,
        TipoParametro Tipo,
        string ValorInicial,
        IReadOnlyList<string>? Opciones = null);

    /// <summary>
    /// Hiperparámetros de DQNAgent y PPOAgent (agents/dqn_agent.py y agents/ppo_agent.py).
    /// Valores iniciales: configs/dqn_impala_10niveles.yaml y configs/ppo_ilimitados.yaml.
    /// </summary>
    public static class CatalogoParametros
    {
        private static readonly string[] Redes = { "impala", "nature" };

        public static IReadOnlyList<DefinicionParametro> Dqn { get; } = new List<DefinicionParametro>
        {
            new("network", "Red neuronal",
                "Red convolucional que ve la imagen. Nature (Mnih et al., 2015) es más sencilla; IMPALA tiene bloques residuales y localiza mucho mejor al ratón en Procgen.",
                TipoParametro.Opciones, "impala", Redes),
            new("double_dqn", "Double DQN",
                "La red online elige la mejor acción y la red objetivo la valora. Reduce la sobreestimación de los valores Q.",
                TipoParametro.Booleano, "false"),
            new("n_step", "Pasos de retorno (n-step)",
                "Recompensas reales que se suman antes de estimar con la red. Más alto propaga antes la recompensa del objetivo, pero con más varianza.",
                TipoParametro.Numero, "1"),
            new("gamma", "Factor de descuento γ",
                "Cuánto valen las recompensas futuras frente a las inmediatas. Cerca de 1, el agente es más paciente.",
                TipoParametro.Numero, "0.99"),
            new("learning_rate", "Tasa de aprendizaje α",
                "Tamaño del paso del optimizador Adam. Muy alta: el entrenamiento se vuelve inestable; muy baja: aprende muy despacio.",
                TipoParametro.Numero, "0.0001"),
            new("batch_size", "Tamaño del minilote",
                "Transiciones del buffer que se usan en cada actualización de la red.",
                TipoParametro.Numero, "128"),
            new("buffer_capacity", "Capacidad del buffer",
                "Experiencias que guarda la memoria de repetición. Más grande: datos más variados, pero más memoria RAM.",
                TipoParametro.Numero, "100000"),
            new("learning_starts", "Pasos antes de aprender",
                "Pasos jugando al azar antes de la primera actualización, para llenar el buffer.",
                TipoParametro.Numero, "5000"),
            new("train_freq", "Frecuencia de entrenamiento",
                "Cada cuántos pasos de entorno se actualiza la red. Más alto: entrena más rápido, pero aprovecha menos cada experiencia.",
                TipoParametro.Numero, "4"),
            new("target_update_freq", "Actualización de la red objetivo (C)",
                "Cada cuántos pasos se copia la red online en la red objetivo. Más alto: objetivos más estables, pero que tardan más en mejorar.",
                TipoParametro.Numero, "1000"),
            new("epsilon_start", "ε inicial",
                "Probabilidad de elegir una acción al azar al empezar (exploración).",
                TipoParametro.Numero, "1.0"),
            new("epsilon_end", "ε final",
                "Probabilidad de acción al azar cuando termina el decaimiento. Un poco de azar evita quedarse atascado.",
                TipoParametro.Numero, "0.05"),
            new("epsilon_decay_steps", "Decaimiento de ε (pasos)",
                "Pasos en los que ε baja del valor inicial al final. Más alto: explora durante más tiempo.",
                TipoParametro.Numero, "100000"),
        };

        public static IReadOnlyList<DefinicionParametro> Ppo { get; } = new List<DefinicionParametro>
        {
            new("network", "Red neuronal",
                "Red convolucional compartida por el actor (política) y el crítico (valor). IMPALA es la del paper de Procgen.",
                TipoParametro.Opciones, "impala", Redes),
            new("gamma", "Factor de descuento γ",
                "Cuánto valen las recompensas futuras. En Procgen se usa 0,999 porque los episodios son largos.",
                TipoParametro.Numero, "0.999"),
            new("lam", "λ de GAE",
                "Mezcla en el cálculo de la ventaja: cerca de 0 se fía más del crítico (menos varianza, más sesgo); cerca de 1 usa más recompensas reales.",
                TipoParametro.Numero, "0.95"),
            new("learning_rate", "Tasa de aprendizaje α",
                "Tamaño del paso de Adam para el actor y el crítico. Muy alta: la política cambia demasiado y puede colapsar.",
                TipoParametro.Numero, "0.0005"),
            new("n_steps", "Pasos por rollout",
                "Pasos que se juegan en cada entorno antes de cada actualización. Lote = pasos por rollout × entornos en paralelo.",
                TipoParametro.Numero, "256"),
            new("n_epochs", "Épocas por lote (K)",
                "Pasadas sobre cada lote recogido. Más épocas aprovechan más los datos, pero alejan la política de la que los recogió.",
                TipoParametro.Numero, "3"),
            new("n_minibatches", "Número de minilotes",
                "En cuántas partes se divide el lote en cada época.",
                TipoParametro.Numero, "8"),
            new("clip_epsilon", "Recorte ε",
                "Cuánto puede cambiar la política en una actualización (recorte del cociente de probabilidades). Es la idea central de PPO.",
                TipoParametro.Numero, "0.2"),
            new("entropy_coef", "Coeficiente de entropía",
                "Premia que la política no esté demasiado segura, para que siga explorando. 0 = sin este premio.",
                TipoParametro.Numero, "0.01"),
            new("max_grad_norm", "Recorte del gradiente",
                "Norma máxima del gradiente: evita actualizaciones demasiado grandes.",
                TipoParametro.Numero, "0.5"),
        };
    }
}
