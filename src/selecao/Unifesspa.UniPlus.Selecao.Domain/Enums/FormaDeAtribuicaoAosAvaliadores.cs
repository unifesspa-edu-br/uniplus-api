namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>Como os cadastros chegam aos avaliadores da banca.</summary>
public enum FormaDeAtribuicaoAosAvaliadores
{
    [CodigoDeContrato("AUTOMATICA", "Automática", Descricao = "O sistema atribui os cadastros aos avaliadores.")]
    Automatica = 1,

    [CodigoDeContrato("MANUAL", "Manual", Descricao = "Uma pessoa autorizada atribui os cadastros aos avaliadores.")]
    Manual = 2,

    [CodigoDeContrato("ESCOLHA_DO_AVALIADOR", "Escolha pelo avaliador", Descricao = "O avaliador assume cadastros disponíveis.")]
    EscolhaDoAvaliador = 3,
}
