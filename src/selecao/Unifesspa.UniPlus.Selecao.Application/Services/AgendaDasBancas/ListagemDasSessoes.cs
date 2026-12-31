namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Lê uma página das sessões da banca, com o nome das pessoas e a presença só para quem a pode registrar. A
/// banca encerrada não traz o que se pode fazer com as sessões.
/// </summary>
public sealed class ListagemDasSessoes(
    IAgendaDasBancasReader reader, LeituraDasRegrasDaChamada chamadas, LeituraDasPessoasDaPagina pessoas, TimeProvider relogio,
    ICadastroDaBancaRepository cadastros, ToleranciaDaPessoaNaSessao tolerancias, IIntegracaoDasSalas integracao)
{
    internal async Task<PaginaDaAgenda<SessaoAgendadaDto>> ListarAsync(ListarSessoesDaBancaQuery query, CancellationToken cancellationToken)
    {
        PaginaDaAgenda<SessaoNaAgenda> pagina = await reader
            .ListarSessoesAsync(new(query.Acesso.Ato.Vinculos.BancaId, query.ChamadaId, query.Pagina), cancellationToken).ConfigureAwait(false);
        ProjecaoDaSessao projecao = new(await LerDaPaginaAsync(query, pagina.Itens, cancellationToken).ConfigureAwait(false));
        return new([.. pagina.Itens.Select(projecao.Projetar)], pagina.Anterior, pagina.Proximo);
    }

    private async Task<LeiturasDaPagina> LerDaPaginaAsync(
        ListarSessoesDaBancaQuery query, IReadOnlyList<SessaoNaAgenda> sessoes, CancellationToken cancellationToken)
    {
        (Guid processoId, Guid bancaId, DateTimeOffset agora) = (query.ProcessoSeletivoId, query.Acesso.Ato.Vinculos.BancaId, relogio.GetUtcNow());
        return new()
        {
            Agora = agora,
            Pessoas = await pessoas.RegistrarELerAsync(query.Acesso, processoId, sessoes, agora, cancellationToken).ConfigureAwait(false),
            PrimeirosDias = await chamadas.PrimeirosDiasAsync(
                processoId, sessoes.Select(static item => item.Sessao.ChamadaId), cancellationToken).ConfigureAwait(false),
            Tolerancias = await tolerancias.LerAsync(
                processoId, [.. sessoes.Select(static item => LeiturasDaPagina.Marcada(item.Sessao))], cancellationToken).ConfigureAwait(false),
            Encerrada = await RecusaDaBancaEncerrada.LerAsync(cadastros, processoId, bancaId, cancellationToken).ConfigureAwait(false) is not null,
            PelaConducao = query.Acesso.PelaConducao,
            IntegracaoLigada = integracao.Ligada,
        };
    }
}
