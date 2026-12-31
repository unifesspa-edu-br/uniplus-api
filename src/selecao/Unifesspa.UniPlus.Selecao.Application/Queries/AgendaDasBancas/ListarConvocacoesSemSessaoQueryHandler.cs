namespace Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

using Wolverine.Attributes;

public static class ListarConvocacoesSemSessaoQueryHandler
{
    [NonTransactional]
    public static async Task<PaginaDaAgenda<ConvocacaoSemSessaoDto>> Handle(
        ListarConvocacoesSemSessaoQuery query, IAgendaDasBancasReader reader, NomesNaAgenda nomes, OfertasNaAgenda ofertas,
        GmailDasConvocacoes gmail, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(nomes);
        ArgumentNullException.ThrowIfNull(ofertas);
        ArgumentNullException.ThrowIfNull(gmail);
        return await ConsultarAsync(query, reader, nomes, ofertas, gmail, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<PaginaDaAgenda<ConvocacaoSemSessaoDto>> ConsultarAsync(
        ListarConvocacoesSemSessaoQuery query, IAgendaDasBancasReader reader, NomesNaAgenda nomes, OfertasNaAgenda ofertas,
        GmailDasConvocacoes gmail, CancellationToken cancellationToken)
    {
        PaginaDaAgenda<ConvocacaoSemSessao> pagina = await reader.ListarConvocacoesSemSessaoAsync(
            new(query.Acesso.Ato.Vinculos.BancaId, query.ChamadaId, query.Pagina), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> lidos = await nomes.RegistrarELerAsync(query.Acesso, query.ProcessoSeletivoId,
            [.. pagina.Itens.Select(static convocacao => convocacao.InscricaoId)], cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, DadosDaOfertaNaAgenda> dados = query.Acesso.PodeAgendar
            ? await ofertas.LerAsync(query.ProcessoSeletivoId, [.. pagina.Itens.Select(static item => item.Id).Distinct()],
                query.Acesso.PodeVerDadosSensiveis, cancellationToken).ConfigureAwait(false)
            : new Dictionary<Guid, DadosDaOfertaNaAgenda>();
        IReadOnlyDictionary<Guid, GmailDaConvocacao> enderecos = query.Acesso.PodeAgendar
            ? await gmail.LerAsync([.. pagina.Itens.Select(static item => item.Id).Distinct()], cancellationToken).ConfigureAwait(false)
            : new Dictionary<Guid, GmailDaConvocacao>();
        return Projetar(pagina, lidos, dados, enderecos);
    }

    private static PaginaDaAgenda<ConvocacaoSemSessaoDto> Projetar(PaginaDaAgenda<ConvocacaoSemSessao> pagina,
        IReadOnlyDictionary<Guid, string> nomes, IReadOnlyDictionary<Guid, DadosDaOfertaNaAgenda> dados,
        IReadOnlyDictionary<Guid, GmailDaConvocacao> enderecos) =>
        new([.. pagina.Itens.Select(convocacao => new ConvocacaoSemSessaoDto(
                convocacao.Id, convocacao.ChamadaId, convocacao.NumeroInscricao, nomes.GetValueOrDefault(convocacao.InscricaoId))
            {
                Curso = dados.GetValueOrDefault(convocacao.Id)?.Curso,
                CidadeDoLocalDeOferta = dados.GetValueOrDefault(convocacao.Id)?.Cidade,
                Modalidade = dados.GetValueOrDefault(convocacao.Id)?.Modalidade,
                Deficiencias = dados.GetValueOrDefault(convocacao.Id)?.Deficiencias,
                Gmail = enderecos.GetValueOrDefault(convocacao.Id)?.Endereco,
                GmailConfirmado = enderecos.GetValueOrDefault(convocacao.Id)?.Confirmado,
            })],
            pagina.Anterior, pagina.Proximo);
}
