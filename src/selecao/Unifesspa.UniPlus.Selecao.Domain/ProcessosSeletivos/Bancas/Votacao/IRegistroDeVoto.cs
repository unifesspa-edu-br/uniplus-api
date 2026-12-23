namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>Um registro de voto em um lugar da banca, como a votação o lê. Só o último registro do lugar vale.</summary>
internal interface IRegistroDeVoto
{
    Guid LugarId { get; }

    /// <summary>A posição deste registro entre os do mesmo lugar, a partir de 1.</summary>
    int NumeroNoLugar { get; }

    Guid DesignacaoDeQuemVotouId { get; }

    FuncaoNaBanca FuncaoDoVoto { get; }

    /// <summary>Se a pessoa passou a votar por outro lugar e deixou este livre. O registro então não tem sentido.</summary>
    bool DeixouOLugar { get; }

    /// <summary>O sentido do voto; nulo quando a pessoa deixou o lugar.</summary>
    SentidoDoMotivo? Sentido { get; }

    string RegistradoPorEmissor { get; }

    string RegistradoPorContaId { get; }

    DateTimeOffset RegistradoEm { get; }
}
