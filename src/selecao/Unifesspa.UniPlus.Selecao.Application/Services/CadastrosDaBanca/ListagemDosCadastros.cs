namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.VotacaoNasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>
/// Lê uma página dos cadastros e registra um acesso por inscrição mostrada antes de ler o número e o nome dela (ADR-0153): sem o registro
/// gravado, nenhum dado da pessoa é lido.
/// </summary>
public sealed class ListagemDosCadastros(ICadastrosDaBancaReader reader, ConfiguracaoVigenteDoProcesso configuracoes,
    ProjecaoDosCadastros projecao, VotacaoNaListaDeCadastros votacao, AcessoAsInscricoesExibidas exibidas)
{
    internal async Task<ListaDeCadastrosDaBanca> ListarAsync(ListarCadastrosDaBancaQuery query, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        FiltroDeCadastros filtro = query.AtribuidaAMim ? leitor.SoOsDele(query.Filtro) : query.Filtro;
        PaginaDeCadastros pagina = await reader.ListarAsync(new(leitor.Visiveis, filtro, query.Pagina), cancellationToken).ConfigureAwait(false);
        await exibidas.RegistrarAsync(leitor.Decisao, pagina.Itens.Select(static item => item.Encaminhamento.InscricaoId), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(configuracoes,
            query.ProcessoSeletivoId, pagina.Itens.Select(static item => item.Encaminhamento.VersaoConfiguracaoId), cancellationToken).ConfigureAwait(false);
        IReadOnlyList<CadastroDaBancaDto> itens = await projecao.ProjetarAsync(leitor, pagina.Itens, versoes, cancellationToken).ConfigureAwait(false);
        itens = await votacao.AcrescentarAsync(leitor, pagina.Itens, versoes, itens, cancellationToken).ConfigureAwait(false);
        return new(itens, pagina.Anterior, pagina.Proximo, pagina.Total);
    }
}
