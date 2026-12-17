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
    IGeracaoDeEnvioAoInepRepository geracoes, IInscritosDaEdicaoDoEnem inscritos)
{
    public async Task<Result<ArquivoDaParteDoEnvioDto>> ObterAsync(
        ObterArquivoDaParteDoEnvioAoInepQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        GeracaoDeEnvioAoInep? envio = await geracoes.ObterAsync(query.ProcessoSeletivoId, query.EtapaProcessoId,
            query.Edicao, query.EnvioId, cancellationToken).ConfigureAwait(false);
        if (envio is null)
        {
            return Falha(NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado, "O envio informado não pertence a esta edição do processo.");
        }
        Guid[] ids = [.. envio.InscricoesNasPartes.Where(i => i.NumeroDaParte == query.NumeroDaParte).Select(i => i.InscricaoId)];
        return ids.Length == 0 ? Falha(NotasDoEnemErrorCodes.ParteDoEnvioNaoEncontrada, "A parte informada não foi encontrada.")
            : await EscreverAsync(envio, query, ids, cancellationToken).ConfigureAwait(false);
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
