namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using System.Security.Cryptography;

using Commands.NotasDoEnem;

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
    LeitorDoEnvioDaEdicao leitor, IInscritosDaEdicaoDoEnem inscritos)
{
    public async Task<Result<ImportacaoDeNotasPreparada>> PrepararAsync(ImportarNotasDoEnemCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            command.ProcessoSeletivoId, command.EtapaProcessoId, command.Edicao,
            command.AtoAutorizado.VersaoConfiguracaoId, exigeNotaDoEnem: true, cancellationToken).ConfigureAwait(false);
        if (ConfiguracaoMudou(escopo))
        {
            return Result<ImportacaoDeNotasPreparada>.ValidationFailure(escopo.Errors);
        }
        (ParteInformadaDoRetorno? parte, IReadOnlyList<FieldError> recusasDaParte) = ParteInformadaDoRetorno.Ler(command.Parte.EnvioId, command.Parte.NumeroDaParte);
        List<FieldError> recusas = [.. recusasDaParte, .. escopo.Errors];
        ConferirEncerramento(escopo, command.AtoAutorizado.Fase.FaseId, recusas);
        IReadOnlyList<Guid>? ids = escopo.IsSuccess && parte is not null
            ? await ObterParteAsync(command, parte, recusas, cancellationToken).ConfigureAwait(false) : null;
        return await PrepararArquivoAsync(command, parte, ids, recusas, cancellationToken).ConfigureAwait(false);
    }

    // A configuração mudada vale mais que qualquer outra recusa: o que se conferiu até aqui não vale mais, então nem a parte
    // nem o arquivo são interpretados.
    private static bool ConfiguracaoMudou(Result<EscopoDeNotasDoEnem> escopo) =>
        escopo.Errors.Any(static recusa => string.Equals(recusa.Error.Code, AtoDaBancaErrorCodes.ConfiguracaoMudou, StringComparison.Ordinal));

    private void ConferirEncerramento(Result<EscopoDeNotasDoEnem> escopo, Guid faseId, List<FieldError> recusas)
    {
        if (!escopo.IsSuccess)
        {
            return;
        }
        DateTimeOffset agora = relogio.GetUtcNow();
        DomainError? periodo = ResolvedorDoEscopoDeNotasDoEnem.ConferirPeriodoDaFase(escopo.Value!, faseId, agora);
        AdicionarRecusa(recusas, periodo);
        DomainError? recusa = ResolvedorDoEscopoDeNotasDoEnem.ConferirInscricoesEncerradas(escopo.Value!, agora, fuso);
        AdicionarRecusa(recusas, recusa);
    }

    private static void AdicionarRecusa(List<FieldError> recusas, DomainError? recusa)
    {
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
        Result<ParteDoEnvioLida> resultado = await leitor.ObterParteAsync(command.ProcessoSeletivoId, command.EtapaProcessoId,
            command.Edicao, parte.EnvioId, parte.NumeroDaParte, cancellationToken).ConfigureAwait(false);
        recusas.AddRange(resultado.Errors);
        return resultado.Value?.InscricaoIds;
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
        int quantidade = ComprovacaoDoRetornoDaParte.QuantosNaoPertencemAParte(calculados.Values.ToArray(), indicesDaParte);
        if (quantidade > 0)
        {
            return RecusarCorrespondencia($"{quantidade} CPF do arquivo não pertencem à parte informada.");
        }
        string hash = Convert.ToHexStringLower(SHA256.HashData(conteudo));
        return Result<ImportacaoDeNotasPreparada>.Success(new(leiaute, hash, linhas, calculados, parte));
    }

    private static Result<ImportacaoDeNotasPreparada> RecusarCorrespondencia(string mensagem) =>
        Result<ImportacaoDeNotasPreparada>.Failure(new DomainError(NotasDoEnemErrorCodes.RetornoNaoCorrespondeAParte, mensagem));
}
