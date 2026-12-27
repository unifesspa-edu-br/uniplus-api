namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>Os motivos da versão regente e a origem do resultado contestado.</summary>
public sealed record MotivosDaDecisao(IReadOnlyList<MotivoDeDecisaoDoProcesso> DaVersao, bool ContestaFaltaDeEnvio);
