namespace Unifesspa.UniPlus.Selecao.Application.DTOs.NotasDoEnem;

using Domain.Entities;

/// <summary>O arquivo de envio ao INEP recém-gerado, com o nome sugerido para o download.</summary>
public sealed record EnvioAoInepGeradoDto(byte[] Conteudo, string NomeSugerido, Guid GeracaoId, int TotalDeCpfs);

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
    IReadOnlyList<ParteDoEnvioDto> Partes)
{
    public static GeracaoDeEnvioDto De(GeracaoDeEnvioAoInep geracao)
    {
        ArgumentNullException.ThrowIfNull(geracao);
        return new GeracaoDeEnvioDto(geracao.Id, geracao.EdicaoCodigo, geracao.LeiauteCodigo, geracao.LeiauteVersao,
            geracao.GeradoPor, geracao.GeradoPorNome, geracao.GeradoEm, geracao.TotalDeCpfs,
            geracao.TotalDePartes, [.. geracao.Partes.Select(static parte => new ParteDoEnvioDto(parte.Numero, parte.TotalDeCpfs))]);
    }
}

public sealed record ParteDoEnvioDto(int Numero, int TotalDeCpfs);
