namespace Unifesspa.UniPlus.Selecao.Application.Services.NotasDoEnem;

using Commands.NotasDoEnem;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.Leiautes;
using Domain.Services;
using Domain.ValueObjects;


using Kernel.Results;


using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;

/// <summary>Confere de novo a versão divulgada sob o bloqueio e registra a importação.</summary>
public sealed class ImportacaoDasNotasDoEnem(ResolvedorDoEscopoDeNotasDoEnem escopos,
    ILoteDeNotasDoEnemRepository lotes, IInscritosDaEdicaoDoEnem inscritos, IUserContext usuario,
    IResolvedorFusoInstitucional fuso)
{
    internal Task<Result<EscopoDeNotasDoEnem>> ResolverEscopoAsync(ImportarNotasDoEnemCommand command, CancellationToken cancellationToken) =>
        escopos.ResolverAsync(command.ProcessoSeletivoId, command.EtapaProcessoId, command.Edicao, true, cancellationToken);

    internal DomainError? ConferirInscricoes(EscopoDeNotasDoEnem escopo, DateTimeOffset agora) =>
        ResolvedorDoEscopoDeNotasDoEnem.ConferirInscricoesEncerradas(escopo, agora, fuso);

    internal async Task<Result<LoteDeNotasDoEnem>> RegistrarAsync(EscopoDeNotasDoEnem escopo,
        ImportacaoDeNotasPreparada preparada, DateTimeOffset agora, CancellationToken cancellationToken)
    {
        IReadOnlyList<InscritoDaEdicao> daEdicao = await inscritos.ListarAsync(
            escopo.ProcessoSeletivoId, escopo.EdicaoCodigo, cancellationToken).ConfigureAwait(false);
        EditalParaApuracaoDaNota edital = EditalParaApuracaoDaNota.De(escopo.Configuracao);
        if (ConferirOfertas(daEdicao, edital) is { } recusa)
        {
            return Result<LoteDeNotasDoEnem>.Failure(recusa);
        }
        LoteDeNotasDoEnem lote = MontarLote(escopo, preparada, agora, daEdicao, edital);
        await lotes.AdicionarAsync(lote, cancellationToken).ConfigureAwait(false);
        return Result<LoteDeNotasDoEnem>.Success(lote);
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

}
