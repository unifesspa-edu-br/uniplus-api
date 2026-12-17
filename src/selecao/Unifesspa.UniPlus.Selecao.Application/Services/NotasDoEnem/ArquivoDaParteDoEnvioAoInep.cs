namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using System.Text.RegularExpressions;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.Leiautes;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Queries.NotasDoEnem;

public sealed partial class ArquivoDaParteDoEnvioAoInep(
    LeitorDoEnvioDaEdicao leitor, IInscritosDaEdicaoDoEnem inscritos)
{
    public async Task<Result<ArquivoDaParteDoEnvioDto>> ObterAsync(
        ObterArquivoDaParteDoEnvioAoInepQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        Result<ParteDoEnvioLida> parte = await leitor.ObterParteAsync(query.ProcessoSeletivoId, query.EtapaProcessoId,
            query.Edicao, query.EnvioId, query.NumeroDaParte, cancellationToken).ConfigureAwait(false);
        return parte.IsFailure ? Result<ArquivoDaParteDoEnvioDto>.ValidationFailure(parte.Errors)
            : await EscreverAsync(parte.Value!.Envio, query, parte.Value.InscricaoIds, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ArquivoDaParteDoEnvioDto>> EscreverAsync(GeracaoDeEnvioAoInep envio,
        ObterArquivoDaParteDoEnvioAoInepQuery query, IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        ILeiauteDeArquivoDoInep? leiaute = CatalogoDeLeiautesDoInep.Padrao.Obter(
            envio.LeiauteCodigo, envio.LeiauteVersao, TipoDeLeiauteDoInep.Envio);
        if (leiaute is not LeiauteDeEnvioDoInep leiauteDeEnvio || !string.Equals(leiaute.Hash, envio.LeiauteHash, StringComparison.Ordinal))
        {
            return Falha(NotasDoEnemErrorCodes.LeiauteIndisponivel, "O leiaute do envio não está disponível.");
        }
        IReadOnlyList<string> cpfs = await inscritos.ListarCpfsDasInscricoesAsync(ids, cancellationToken).ConfigureAwait(false);
        return Result<ArquivoDaParteDoEnvioDto>.Success(new(EscritorDeArquivoDeEnvio.Escrever(leiauteDeEnvio, cpfs),
            NomeDoArquivo(query.Edicao, query.NumeroDaParte)));
    }

    private static Result<ArquivoDaParteDoEnvioDto> Falha(string codigo, string mensagem) =>
        Result<ArquivoDaParteDoEnvioDto>.Failure(new DomainError(codigo, mensagem));

    private static string NomeDoArquivo(string edicao, int numero) =>
        $"envio-inep-enem-{NaoSeguro().Replace(edicao, "_")}-parte-{numero}.txt";

    [GeneratedRegex("[^A-Za-z0-9_-]")]
    private static partial Regex NaoSeguro();
}
