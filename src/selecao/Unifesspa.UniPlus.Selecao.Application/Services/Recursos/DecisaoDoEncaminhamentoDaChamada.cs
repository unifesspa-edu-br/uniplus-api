namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

internal enum SituacaoDoEncaminhamentoDaChamada
{
    /// <summary>Uma banca foi escolhida.</summary>
    Escolhida,
    /// <summary>As bancas mudaram durante a escolha.</summary>
    BancasMudaram,
    /// <summary>A convocação não foi encontrada.</summary>
    ConvocacaoNaoEncontrada,
    /// <summary>A análise não foi identificada.</summary>
    AnaliseNaoIdentificada,
    /// <summary>A unidade deve escolher a banca.</summary>
    UnidadeEscolheABanca,
    /// <summary>Não se sabe quem avaliou a pessoa.</summary>
    QuemAvaliouDesconhecido,
    /// <summary>Nenhuma banca está apta.</summary>
    SemBancaApta,
    /// <summary>O destino não foi definido.</summary>
    DestinoNaoDefinido,
}

internal sealed record DecisaoDoEncaminhamentoDaChamada(
    SituacaoDoEncaminhamentoDaChamada Situacao, Guid? Banca, Guid? Versao)
{
    internal static DecisaoDoEncaminhamentoDaChamada Escolhida(Guid banca, Guid versao) =>
        new(SituacaoDoEncaminhamentoDaChamada.Escolhida, banca, versao);

    internal static DecisaoDoEncaminhamentoDaChamada Aguarda(SituacaoDoEncaminhamentoDaChamada situacao) =>
        situacao == SituacaoDoEncaminhamentoDaChamada.Escolhida
            ? throw new ArgumentException("A situação escolhida exige banca e versão.", nameof(situacao))
            : new(situacao, null, null);
}
