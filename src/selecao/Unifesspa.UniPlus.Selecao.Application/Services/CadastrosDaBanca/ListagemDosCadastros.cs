namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Lê uma página dos cadastros e registra um acesso por inscrição mostrada, antes de devolvê-la (ADR-0153).</summary>
public sealed class ListagemDosCadastros(ICadastrosDaBancaReader reader, ConfiguracaoVigenteDoProcesso configuracoes,
    ProjecaoDosCadastros projecao, AcessoAsInscricoesExibidas exibidas)
{
    internal async Task<ListaDeCadastrosDaBanca> ListarAsync(ListarCadastrosDaBancaQuery query, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        PaginaDeCadastros pagina = await reader.ListarAsync(new(leitor.Visiveis, query.Filtro, query.Pagina), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(configuracoes,
            query.ProcessoSeletivoId, pagina.Itens.Select(static item => item.Encaminhamento.VersaoConfiguracaoId), cancellationToken).ConfigureAwait(false);
        IReadOnlyList<CadastroDaBancaDto> itens = await projecao.ProjetarAsync(leitor, pagina.Itens, versoes, cancellationToken).ConfigureAwait(false);
        await exibidas.RegistrarAsync(leitor.Decisao, pagina.Itens.Select(static item => item.Encaminhamento.InscricaoId), cancellationToken).ConfigureAwait(false);
        return new(itens, pagina.Anterior, pagina.Proximo, pagina.Total);
    }
}
