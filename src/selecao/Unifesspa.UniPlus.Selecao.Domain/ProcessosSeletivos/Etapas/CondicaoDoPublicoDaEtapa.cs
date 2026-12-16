namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>A declaração de público exigida de cada etapa.</summary>
public static class CondicaoDoPublicoDaEtapa
{
    public static DomainError Obrigatoria() => new(
        EtapaProcessoErrorCodes.CondicaoDoPublicoObrigatoria,
        "A etapa precisa declarar a condição de público.");
}
