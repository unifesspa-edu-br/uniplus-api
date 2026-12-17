namespace Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;

using Domain.Entities;

/// <summary>Uma geração do arquivo de envio, como o histórico a mostra. Sem o arquivo nem os CPFs.</summary>
public sealed record GeracaoDeEnvioDto(
    Guid Id,
    string Edicao,
    string LeiauteCodigo,
    string LeiauteVersao,
    string GeradoPor,
    string? GeradoPorNome,
    DateTimeOffset GeradoEm,
    int TotalDeCpfs,
    int TotalDePartes,
    int PartesRecebidas,
    IReadOnlyList<ParteDoEnvioDto> Partes)
{
    /// <summary>Monta o envio com os recebimentos dele; quem chama entrega só os recebimentos deste envio.</summary>
    public static GeracaoDeEnvioDto De(GeracaoDeEnvioAoInep geracao, IReadOnlyList<RecebimentoDeParteDoEnvio> recebimentos)
    {
        ArgumentNullException.ThrowIfNull(geracao);
        ArgumentNullException.ThrowIfNull(recebimentos);
        ILookup<int, RecebimentoDeParteDoEnvio> porParte = recebimentos.ToLookup(recebimento => recebimento.NumeroDaParte);
        ParteDoEnvioDto[] partes = [.. geracao.Partes.Select(parte => new ParteDoEnvioDto(parte.Numero, parte.TotalDeCpfs,
            [.. porParte[parte.Numero].Select(recebimento => new RecebimentoDaParteDto(
                recebimento.Id, recebimento.ImportacaoId, recebimento.RecebidoEm))]))];
        return new GeracaoDeEnvioDto(geracao.Id, geracao.EdicaoCodigo, geracao.LeiauteCodigo, geracao.LeiauteVersao,
            geracao.GeradoPor, geracao.GeradoPorNome, geracao.GeradoEm, geracao.TotalDeCpfs, geracao.TotalDePartes,
            partes.Count(parte => parte.Recebimentos.Count > 0), partes);
    }
}

public sealed record ParteDoEnvioDto(int Numero, int TotalDeCpfs, IReadOnlyList<RecebimentoDaParteDto> Recebimentos);

public sealed record RecebimentoDaParteDto(Guid Id, Guid ImportacaoId, DateTimeOffset RecebidoEm);
