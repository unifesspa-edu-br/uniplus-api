namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Lê uma página dos cadastros e registra um acesso por inscrição mostrada, antes de devolvê-la (ADR-0153).</summary>
public sealed class ListagemDosCadastros(ICadastrosDaBancaReader reader, ConfiguracaoVigenteDoProcesso configuracoes,
    ProjecaoDosCadastros projecao, IVerificadorDeAcesso verificador)
{
    internal async Task<ListaDeCadastrosDaBanca> ListarAsync(ListarCadastrosDaBancaQuery query, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        PaginaDeCadastros pagina = await reader.ListarAsync(new(leitor.Visiveis, query.Filtro, query.Pagina), cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(configuracoes,
            query.ProcessoSeletivoId, pagina.Itens.Select(static item => item.Encaminhamento.VersaoConfiguracaoId), cancellationToken).ConfigureAwait(false);
        IReadOnlyList<CadastroDaBancaDto> itens = await projecao.ProjetarAsync(leitor, pagina.Itens, versoes, cancellationToken).ConfigureAwait(false);
        await RegistrarAsync(leitor, pagina.Itens, cancellationToken).ConfigureAwait(false);
        return new(itens, pagina.Anterior, pagina.Proximo, pagina.Total);
    }

    private Task RegistrarAsync(LeitorDosCadastros leitor, IReadOnlyList<CadastroRecebido> itens, CancellationToken cancellationToken) =>
        itens.Count == 0
            ? Task.CompletedTask
            : verificador.RegistrarParaCadaAsync(leitor.Decisao, ResourceTiposSelecao.Inscricao,
                [.. itens.Select(static item => item.Encaminhamento.InscricaoId).Distinct()], resourceEhInscricao: true, cancellationToken);
}
