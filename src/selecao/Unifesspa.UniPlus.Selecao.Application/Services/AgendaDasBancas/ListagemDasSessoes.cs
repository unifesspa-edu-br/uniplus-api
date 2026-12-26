namespace Unifesspa.UniPlus.Selecao.Application.Services.AgendaDasBancas;

using Unifesspa.UniPlus.Selecao.Application.DTOs.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

/// <summary>Lê uma página das sessões da banca, com o número e o nome das pessoas. A banca encerrada não traz ações.</summary>
public sealed class ListagemDasSessoes(
    IAgendaDasBancasReader reader, LeituraDasRegrasDaChamada chamadas, NomesNaAgenda nomes, TimeProvider relogio,
    ICadastroDaBancaRepository cadastros)
{
    internal async Task<PaginaDaAgenda<SessaoAgendadaDto>> ListarAsync(ListarSessoesDaBancaQuery query, CancellationToken cancellationToken)
    {
        Guid bancaId = query.Acesso.Ato.Vinculos.BancaId;
        PaginaDaAgenda<SessaoNaAgenda> pagina = await reader.ListarSessoesAsync(new(bancaId, query.ChamadaId, query.Pagina), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, PrimeiroDiaPermitido> primeirosDias = await chamadas.PrimeirosDiasAsync(
            query.ProcessoSeletivoId, pagina.Itens.Select(static item => item.Sessao.ChamadaId), cancellationToken).ConfigureAwait(false);
        Guid[] inscricoes = [.. pagina.Itens.SelectMany(static item => item.Vigentes).Select(static vigente => vigente.InscricaoId).Distinct()];
        IReadOnlyDictionary<Guid, string> daPagina = await nomes.RegistrarELerAsync(query.Acesso, query.ProcessoSeletivoId, inscricoes, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, string> numeros = await reader.LerNumerosAsync(inscricoes, cancellationToken).ConfigureAwait(false);
        bool comAcoes = query.Acesso.PodeAgendar && await RecusaDaBancaEncerrada
            .LerAsync(cadastros, query.ProcessoSeletivoId, bancaId, cancellationToken).ConfigureAwait(false) is null;
        ProjecaoDaSessao projecao = new(daPagina, numeros, comAcoes ? query.Acesso : null, relogio.GetUtcNow());
        return new([.. pagina.Itens.Select(item => projecao.Projetar(item, primeirosDias[item.Sessao.ChamadaId]))], pagina.Anterior, pagina.Proximo);
    }
}
