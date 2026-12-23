namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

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
    LeitorDoEnvioDaEdicao leitor, IInscritosDaEdicaoDoEnem inscritos, ConferenciaDoArquivoDepoisDaPublicacao depoisDaPublicacao)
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
        return await PrepararArquivoAsync(command, escopo, parte, ids, recusas, cancellationToken).ConfigureAwait(false);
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
        Result<EscopoDeNotasDoEnem> escopo, ParteInformadaDoRetorno? parte, IReadOnlyList<Guid>? ids, List<FieldError> recusas,
        CancellationToken cancellationToken)
    {
        (ILeiauteDeArquivoDoInep? leiaute, Result<ArquivoDeRetornoLido>? lido) = LerArquivo(command, recusas);
        if (recusas.Count == 0)
        {
            Result<ImportacaoDeNotasPreparada> conferida = await ConferirPertencimentoAsync(command.Conteudo,
                (LeiauteDeRetornoDoInep)leiaute!, lido!.Value!.Linhas, parte!, ids!, cancellationToken).ConfigureAwait(false);
            if (conferida.IsSuccess)
            {
                return conferida;
            }
            recusas.AddRange(conferida.Errors);
        }
        await SomarARecusaDaPublicacaoAsync(escopo, command.Conteudo, lido, recusas, cancellationToken).ConfigureAwait(false);
        return Result<ImportacaoDeNotasPreparada>.ValidationFailure(recusas);
    }

    // Arquivo que não se lê dispensa a recusa pela publicação: o corrigido pode ser um já importado.
    private async Task SomarARecusaDaPublicacaoAsync(Result<EscopoDeNotasDoEnem> escopo, byte[] conteudo,
        Result<ArquivoDeRetornoLido>? lido, List<FieldError> recusas, CancellationToken cancellationToken)
    {
        if (escopo.IsSuccess && lido is not { IsFailure: true })
        {
            AdicionarRecusa(recusas, await depoisDaPublicacao.DoArquivoAsync(escopo.Value!, conteudo, cancellationToken).ConfigureAwait(false));
        }
    }

    private static (ILeiauteDeArquivoDoInep? Leiaute, Result<ArquivoDeRetornoLido>? Lido) LerArquivo(
        ImportarNotasDoEnemCommand command, List<FieldError> recusas)
    {
        Result<ILeiauteDeArquivoDoInep> leiaute = ResolvedorDoEscopoDeNotasDoEnem.ObterLeiaute(
            command.LeiauteCodigo, command.LeiauteVersao, TipoDeLeiauteDoInep.Retorno);
        recusas.AddRange(leiaute.Errors);
        Result<ArquivoDeRetornoLido>? lido = leiaute.IsSuccess ? Ler(command.Conteudo, (LeiauteDeRetornoDoInep)leiaute.Value!) : null;
        recusas.AddRange(lido?.Errors ?? []);
        return (leiaute.Value, lido);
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
        return Result<ImportacaoDeNotasPreparada>.Success(
            new(leiaute, ConferenciaDoArquivoDepoisDaPublicacao.HashDe(conteudo), linhas, calculados, parte));
    }

    private static Result<ImportacaoDeNotasPreparada> RecusarCorrespondencia(string mensagem) =>
        Result<ImportacaoDeNotasPreparada>.Failure(new DomainError(NotasDoEnemErrorCodes.RetornoNaoCorrespondeAParte, mensagem));
}
