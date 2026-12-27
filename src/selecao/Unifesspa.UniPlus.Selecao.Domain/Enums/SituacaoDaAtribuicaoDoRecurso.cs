namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Com quem está o recurso onde uma só pessoa decide, visto por quem consulta. Calcula-se na consulta e não é gravada.</summary>
public enum SituacaoDaAtribuicaoDoRecurso
{
    /// <summary>Ninguém assumiu nem recebeu o recurso.</summary>
    [CodigoDeContrato("LIVRE", "Livre")]
    Livre,

    /// <summary>O recurso está com quem consulta.</summary>
    [CodigoDeContrato("COM_VOCE", "Com você")]
    ComQuemConsulta,

    /// <summary>O recurso está com outra pessoa em exercício na banca ou já foi decidido.</summary>
    [CodigoDeContrato("COM_OUTRA_PESSOA", "Com outra pessoa")]
    ComOutraPessoa,

    /// <summary>Quem está com o recurso ainda não decidido deixou de estar em exercício na banca.</summary>
    [CodigoDeContrato("AGUARDA_NOVA_ATRIBUICAO", "Aguarda nova atribuição")]
    AguardaNovaAtribuicao,
}
