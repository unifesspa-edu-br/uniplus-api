namespace Unifesspa.UniPlus.Autorizacao.Application.Queries.Concessoes;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Application.DTOs;
using Unifesspa.UniPlus.Autorizacao.Application.Mappings;
using Unifesspa.UniPlus.Autorizacao.Application.Queries.Providencias;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;

/// <summary>
/// A trilha da concessão, montada na leitura a partir das fontes que a contam, sem tabela de eventos: a própria concessão,
/// com o vencimento derivado da vigência; a origem, pela porta <see cref="IEventosDaOrigem"/>; as decisões das revisões
/// periódicas e da revisão das concessões; e as providências solicitadas sobre ela, com o desfecho de cada uma.
/// </summary>
public sealed class TrilhaDaConcessao
{
    private readonly IRevisaoDeAcessosRepository _revisoes;
    private readonly IRevisaoDasConcessoesRepository _revisoesDasConcessoes;
    private readonly IProvidenciaRepository _providencias;
    private readonly IEnumerable<IEventosDaOrigem> _origens;
    private readonly TimeProvider _clock;
    private readonly ITermoDeConfidencialidadeRepository _termos;

    public TrilhaDaConcessao(
        IRevisaoDeAcessosRepository revisoes,
        IRevisaoDasConcessoesRepository revisoesDasConcessoes,
        IProvidenciaRepository providencias,
        IEnumerable<IEventosDaOrigem> origens,
        TimeProvider clock,
        ITermoDeConfidencialidadeRepository termos)
    {
        ArgumentNullException.ThrowIfNull(revisoes);
        ArgumentNullException.ThrowIfNull(revisoesDasConcessoes);
        ArgumentNullException.ThrowIfNull(providencias);
        ArgumentNullException.ThrowIfNull(origens);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(termos);

        _revisoes = revisoes;
        _revisoesDasConcessoes = revisoesDasConcessoes;
        _providencias = providencias;
        _origens = origens;
        _clock = clock;
        _termos = termos;
    }

    /// <summary>
    /// Os eventos da concessão em ordem cronológica. Cada providência exposta, com fundamento, motivo e identidades, é
    /// registrada antes, pela permissão que dá a leitura das providências (ADR-0153); quem não tem nenhuma delas não as vê.
    /// </summary>
    /// <param name="verificador">O ponto de decisão da requisição, que avalia e registra a leitura das providências.</param>
    public async Task<IReadOnlyList<EventoDaTrilhaDto>> MontarAsync(Concessao concessao, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(concessao);
        ArgumentNullException.ThrowIfNull(verificador);

        List<EventoDaTrilhaDto> eventos = [.. ConcessaoMapping.EventosDaConcessao(concessao, _clock.GetUtcNow())];
        eventos.AddRange(await DaOrigemAsync(concessao, cancellationToken).ConfigureAwait(false));
        eventos.AddRange(await DosAceitesAsync(concessao.Id, cancellationToken).ConfigureAwait(false));

        // A decisão da revisão é lida dos itens, e as da revisão das concessões, das decisões dela: o decisor humano da recusa
        // aparece com sua identidade, e o sistema como ator.
        eventos.AddRange((await _revisoes.ListarDecisoesDaConcessaoAsync(concessao.Id, cancellationToken).ConfigureAwait(false)).Select(RevisaoMapping.ToEvento));
        eventos.AddRange((await _revisoesDasConcessoes.ListarDecisoesDaConcessaoAsync(concessao.Id, cancellationToken).ConfigureAwait(false)).Select(MigracaoMapping.ToEvento));
        eventos.AddRange(await DasProvidenciasAsync(concessao.Id, verificador, cancellationToken).ConfigureAwait(false));

        return [.. eventos.OrderBy(static e => e.Instante)];
    }

    private async Task<IEnumerable<EventoDaTrilhaDto>> DosAceitesAsync(Guid concessaoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<AceiteDoTermoDeConfidencialidade> aceites = await _termos.ListarAceitesDaConcessaoAsync(concessaoId, cancellationToken).ConfigureAwait(false);
        return aceites.Select(static aceite => EventoDaTrilhaDto.DaPessoa(
            TipoDoEventoDoHistoricoDaConcessao.AceiteDoTermoNoUso, aceite.AceitoEm,
            new IdentidadeDto(aceite.PessoaEmissor, aceite.PessoaContaId, aceite.PessoaNome),
            $"Versão {aceite.Numero}, resumo {aceite.Resumo}."));
    }

    private async Task<IEnumerable<EventoDaTrilhaDto>> DasProvidenciasAsync(Guid concessaoId, IVerificadorDeAcesso verificador, CancellationToken cancellationToken)
    {
        IReadOnlyList<Providencia> providencias = await _providencias.ListarDaConcessaoAsync(concessaoId, cancellationToken).ConfigureAwait(false);

        return (await AcessoAProvidencia.LiberarAsync(verificador, providencias, cancellationToken).ConfigureAwait(false))
            .SelectMany(ProvidenciaMapping.EventosDaTrilha);
    }

    private async Task<IReadOnlyList<EventoDaTrilhaDto>> DaOrigemAsync(Concessao concessao, CancellationToken cancellationToken)
    {
        IEventosDaOrigem? origem = _origens.FirstOrDefault(o => o.Tipo == concessao.OrigemTipo);

        return origem is null ? [] : await origem.ObterAsync(concessao.OrigemId, cancellationToken).ConfigureAwait(false) ?? [];
    }
}
