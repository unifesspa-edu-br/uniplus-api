namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using System.Security.Cryptography;

using Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.Leiautes;
using Domain.Services;
using Domain.ValueObjects;

using Kernel.Results;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>Confere o escopo e o retorno do INEP e calcula os índices antes do bloqueio do processo.</summary>
public sealed class PreparacaoDaImportacaoDeNotas(ResolvedorDoEscopoDeNotasDoEnem escopos,
    IIndiceCegoDoCpf indices, IResolvedorFusoInstitucional fuso, TimeProvider relogio,
    IGeracaoDeEnvioAoInepRepository geracoes, IInscritosDaEdicaoDoEnem inscritos)
{
    public async Task<Result<ImportacaoDeNotasPreparada>> PrepararAsync(ImportarNotasDoEnemCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        (ParteInformadaDoRetorno? parte, IReadOnlyList<FieldError> recusasDaParte) = ParteInformadaDoRetorno.Ler(command.Parte.EnvioId, command.Parte.NumeroDaParte);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            command.ProcessoSeletivoId, command.EtapaProcessoId, command.Edicao, true, cancellationToken).ConfigureAwait(false);
        List<FieldError> recusas = [.. recusasDaParte, .. escopo.Errors];
        ConferirEncerramento(escopo, recusas);
        IReadOnlyList<Guid>? ids = escopo.IsSuccess && parte is not null
            ? await ObterParteAsync(command, parte, recusas, cancellationToken).ConfigureAwait(false) : null;
        return await PrepararArquivoAsync(command, parte, ids, recusas, cancellationToken).ConfigureAwait(false);
    }

    private void ConferirEncerramento(Result<EscopoDeNotasDoEnem> escopo, List<FieldError> recusas)
    {
        DomainError? recusa = escopo.IsSuccess
            ? ResolvedorDoEscopoDeNotasDoEnem.ConferirInscricoesEncerradas(escopo.Value!, relogio.GetUtcNow(), fuso) : null;
        if (recusa is not null)
        {
            recusas.Add(new FieldError(null, recusa));
        }
    }

    private async Task<Result<ImportacaoDeNotasPreparada>> PrepararArquivoAsync(ImportarNotasDoEnemCommand command,
        ParteInformadaDoRetorno? parte, IReadOnlyList<Guid>? ids, List<FieldError> recusas, CancellationToken cancellationToken)
    {
        Result<ILeiauteDeArquivoDoInep> leiaute = ResolvedorDoEscopoDeNotasDoEnem.ObterLeiaute(
            command.LeiauteCodigo, command.LeiauteVersao, TipoDeLeiauteDoInep.Retorno);
        recusas.AddRange(leiaute.Errors);
        Result<ArquivoDeRetornoLido>? lido = leiaute.IsSuccess ? Ler(command.Conteudo, (LeiauteDeRetornoDoInep)leiaute.Value!) : null;
        if (lido is not null)
        {
            recusas.AddRange(lido.Errors);
        }
        if (recusas.Count > 0)
        {
            return Result<ImportacaoDeNotasPreparada>.ValidationFailure(recusas);
        }
        return await ConferirPertencimentoAsync(command.Conteudo, (LeiauteDeRetornoDoInep)leiaute.Value!,
            lido!.Value!.Linhas, parte!, ids!, cancellationToken).ConfigureAwait(false);
    }

    private static Result<ArquivoDeRetornoLido> Ler(byte[] conteudo, LeiauteDeRetornoDoInep leiaute)
    {
        if (conteudo.Length == 0)
        {
            return Result<ArquivoDeRetornoLido>.Failure(RecusasDoArquivoDoInep.Vazio.Error!);
        }
        return conteudo.LongLength > LimitesDoArquivoDoInep.TamanhoMaximoEmBytes
            ? Result<ArquivoDeRetornoLido>.Failure(RecusasDoArquivoDoInep.GrandeDemais.Error!)
            : LeitorDeArquivoDoInep.Ler(conteudo, leiaute);
    }

    private async Task<IReadOnlyList<Guid>?> ObterParteAsync(ImportarNotasDoEnemCommand command,
        ParteInformadaDoRetorno parte, List<FieldError> recusas, CancellationToken cancellationToken)
    {
        GeracaoDeEnvioAoInep? envio = await geracoes.ObterAsync(command.ProcessoSeletivoId, command.EtapaProcessoId,
            command.Edicao, parte.EnvioId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Guid>? ids = envio?.InscricaoIdsDaParte(parte.NumeroDaParte);
        if (ids is null || ids.Count == 0)
        {
            string codigo = envio is null ? NotasDoEnemErrorCodes.EnvioAoInepNaoEncontrado : NotasDoEnemErrorCodes.ParteDoEnvioNaoEncontrada;
            string mensagem = envio is null ? "O envio informado não pertence a esta edição do processo." : "A parte informada não foi encontrada.";
            recusas.Add(new FieldError(null, new DomainError(codigo, mensagem)));
        }
        return ids;
    }

    private async Task<Result<ImportacaoDeNotasPreparada>> ConferirPertencimentoAsync(byte[] conteudo, LeiauteDeRetornoDoInep leiaute,
        IReadOnlyList<LinhaDeRetorno> linhas, ParteInformadaDoRetorno parte, IReadOnlyList<Guid> ids, CancellationToken cancellationToken)
    {
        string[] cpfs = [.. linhas.Select(static linha => linha.Cpf).Distinct(StringComparer.Ordinal)];
        if (!ComprovacaoDoRetornoDaParte.CabeNaParte(cpfs.Length, ids.Count))
        {
            return RecusarCorrespondencia($"{cpfs.Length} CPF distintos no arquivo excedem as {ids.Count} pessoas da parte informada.");
        }
        IReadOnlyDictionary<string, IndiceCegoDoCpf> calculados = await indices.CalcularAsync(cpfs, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<IndiceCegoDoCpf> indicesDaParte = await inscritos.ListarIndicesDasInscricoesAsync(ids, cancellationToken).ConfigureAwait(false);
        if (!ComprovacaoDoRetornoDaParte.PertenceTodoOArquivoAParte(calculados.Values.ToArray(), indicesDaParte))
        {
            int quantidade = calculados.Values.Count(indice => !indicesDaParte.Contains(indice));
            return RecusarCorrespondencia($"{quantidade} CPF do arquivo não pertencem à parte informada.");
        }
        string hash = Convert.ToHexStringLower(SHA256.HashData(conteudo));
        return Result<ImportacaoDeNotasPreparada>.Success(new(leiaute, hash, linhas, calculados, parte));
    }

    private static Result<ImportacaoDeNotasPreparada> RecusarCorrespondencia(string mensagem) =>
        Result<ImportacaoDeNotasPreparada>.Failure(new DomainError(NotasDoEnemErrorCodes.RetornoNaoCorrespondeAParte, mensagem));
}
