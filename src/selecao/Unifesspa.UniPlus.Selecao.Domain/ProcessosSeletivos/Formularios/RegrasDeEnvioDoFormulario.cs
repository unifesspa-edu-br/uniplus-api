namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed record RegrasDeEnvioDoFormulario(ConsequenciaDoDescumprimento? ConsequenciaDaFalta, JanelaDeTempo? Prazo, string? EtapaProdutoraChave = null, bool? PermiteEnviarComOCadastroEmAnalise = null);
