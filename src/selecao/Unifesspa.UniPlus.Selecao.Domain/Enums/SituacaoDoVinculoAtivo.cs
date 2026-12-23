namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>O que se sabe do vínculo ativo de graduação da pessoa convocada na Unifesspa.</summary>
public enum SituacaoDoVinculoAtivo
{
    /// <summary>Nenhum documento do formulário depende do vínculo.</summary>
    [CodigoDeContrato("NAO_SE_APLICA", "Não se aplica")]
    NaoSeAplica = 1,

    /// <summary>O sistema acadêmico ainda não respondeu. Nunca quer dizer que a pessoa não tem vínculo.</summary>
    [CodigoDeContrato("PENDENTE", "Ainda não verificado")]
    Pendente = 2,

    [CodigoDeContrato("COM_VINCULO", "Com vínculo")]
    ComVinculo = 3,

    [CodigoDeContrato("SEM_VINCULO", "Sem vínculo")]
    SemVinculo = 4,
}
