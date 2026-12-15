namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.Leiautes;
using Domain.Services;
using Domain.ValueObjects;

using DTOs.NotasDoEnem;

using Kernel.Results;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>Confere de novo a versão divulgada sob o bloqueio e registra a importação.</summary>
public sealed partial class ImportacaoDasNotasDoEnem(ResolvedorDoEscopoDeNotasDoEnem escopos,
    ILoteDeNotasDoEnemRepository lotes, IInscritosDaEdicaoDoEnem inscritos, IUserContext usuario,
    IResolvedorFusoInstitucional fuso, DetalheDoLoteDeNotasMontador detalhes, ILogger<ImportacaoDasNotasDoEnem> logger)
{
    public async Task<Result<(LoteDeNotasDoEnem Lote, bool Criado)>> ConcluirAsync(ImportarNotasDoEnemCommand command,
        ImportacaoDeNotasPreparada preparada, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(preparada);
        Result<EscopoDeNotasDoEnem> escopo = await escopos.ResolverAsync(
            command.ProcessoSeletivoId, command.EtapaProcessoId, command.Edicao, true, cancellationToken).ConfigureAwait(false);
        if (escopo.IsFailure)
        {
            return Result<(LoteDeNotasDoEnem, bool)>.Failure(escopo.Error!);
        }
        DomainError? recusa = ResolvedorDoEscopoDeNotasDoEnem.ConferirInscricoesEncerradas(escopo.Value!, agora, fuso);
        return recusa is not null ? Result<(LoteDeNotasDoEnem, bool)>.Failure(recusa)
            : await ObterOuRegistrarAsync(escopo.Value!, preparada, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<(LoteDeNotasDoEnem, bool)>> ObterOuRegistrarAsync(EscopoDeNotasDoEnem escopo,
        ImportacaoDeNotasPreparada preparada, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        LoteDeNotasDoEnem? existente = await lotes.ObterImportacaoDoMesmoArquivoEVersaoAsync(
            escopo.ProcessoSeletivoId, escopo.EtapaProcessoId, escopo.EdicaoCodigo,
            escopo.VersaoConfiguracaoId, preparada.ArquivoHash, cancellationToken).ConfigureAwait(false);
        if (existente is not null)
        {
            return Result<(LoteDeNotasDoEnem, bool)>.Success((existente, false));
        }
        return await RegistrarAsync(escopo, preparada, agora, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<(LoteDeNotasDoEnem, bool)>> RegistrarAsync(EscopoDeNotasDoEnem escopo,
        ImportacaoDeNotasPreparada preparada, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        IReadOnlyList<InscritoDaEdicao> daEdicao = await inscritos.ListarAsync(
            escopo.ProcessoSeletivoId, escopo.EdicaoCodigo, cancellationToken).ConfigureAwait(false);
        EditalParaApuracaoDaNota edital = EditalParaApuracaoDaNota.De(escopo.Configuracao);
        if (ConferirOfertas(daEdicao, edital) is { } recusa)
        {
            return Result<(LoteDeNotasDoEnem, bool)>.Failure(recusa);
        }
        LoteDeNotasDoEnem lote = MontarLote(escopo, preparada, agora, daEdicao, edital);
        await lotes.AdicionarAsync(lote, cancellationToken).ConfigureAwait(false);
        return Result<(LoteDeNotasDoEnem, bool)>.Success((lote, true));
    }

    private static DomainError? ConferirOfertas(IReadOnlyList<InscritoDaEdicao> inscritos, EditalParaApuracaoDaNota edital)
    {
        int foraDoEdital = inscritos.Count(i => i.OfertasConcorridas.Any(o => !edital.GrupoPorOferta.ContainsKey(o)));
        return foraDoEdital == 0 ? null : new DomainError(NotasDoEnemErrorCodes.OfertaDeInscricaoForaDoEdital,
            $"{foraDoEdital} inscrição(ões) da edição concorre(m) a um curso que não está no edital divulgado. Confira a retificação do edital e a situação dessas inscrições antes de importar.");
    }

    private LoteDeNotasDoEnem MontarLote(EscopoDeNotasDoEnem escopo, ImportacaoDeNotasPreparada preparada,
        DateTimeOffset agora, IReadOnlyList<InscritoDaEdicao> daEdicao, EditalParaApuracaoDaNota edital)
    {
        ResultadoDoCruzamento cruzamento = CruzamentoDasNotasComInscritos.Cruzar(preparada.Linhas, preparada.IndicePorCpf, daEdicao);
        IReadOnlyList<AvaliacaoApurada> avaliacoes = ApuracaoDaNotaDoEnem.ApurarDoLote(cruzamento, daEdicao, edital.GrupoPorOferta, edital.Quadro);
        return LoteDeNotasDoEnem.Registrar(new(escopo.ProcessoSeletivoId, escopo.EtapaProcessoId, escopo.EdicaoCodigo),
            new(preparada.LeiauteCodigo, preparada.LeiauteVersao, preparada.LeiauteHash, preparada.ArquivoHash),
            new(usuario.UserId ?? string.Empty, usuario.NomeCompleto, agora), preparada.Linhas.Length,
            escopo.VersaoConfiguracaoId, cruzamento, avaliacoes);
    }

    public async Task<Result<ImportacaoDeNotasDto>> ResponderAsync(LoteDeNotasDoEnem lote, bool criado, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lote);
        RegistrarResultadoNoLog(lote, criado);
        return Result<ImportacaoDeNotasDto>.Success(new(await detalhes.MontarAsync(lote, true, cancellationToken).ConfigureAwait(false), criado));
    }

    private void RegistrarResultadoNoLog(LoteDeNotasDoEnem lote, bool criado) =>
        LogImportacao(lote.Id, lote.ProcessoSeletivoId,
            criado ? lote.TotalDeInscritosComNota + lote.TotalDeInscritosEmConflito : 0);

    [LoggerMessage(Level = LogLevel.Information, Message = "Importação {LoteId} de notas do ENEM no processo {ProcessoId}: {PessoasAtualizadas} pessoas atualizadas")]
    private partial void LogImportacao(Guid loteId, Guid processoId, int pessoasAtualizadas);
}
