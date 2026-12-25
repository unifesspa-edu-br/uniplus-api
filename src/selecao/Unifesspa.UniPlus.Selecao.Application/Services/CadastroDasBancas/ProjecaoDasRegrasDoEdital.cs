namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastroDasBancas;

using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// O que a análise mostra, só para leitura, das regras do edital: quem cuida das bancas as vê aqui sem precisar ler a configuração do
/// processo.
/// </summary>
internal static class ProjecaoDasRegrasDoEdital
{
    internal static AnaliseComBancasDto Acrescentar(AnaliseComBancasDto naLista, AnaliseNaUnidade naUnidade) => naLista with
    {
        ModalidadesAtendidas = naUnidade.Modalidades,
        AtendeTodasAsModalidades = naUnidade.AtendeTodasAsModalidades,
        FaseOrganizadaEmChamadas = naUnidade.Analise.FaseOrganizadaEmChamadas,
        Categorias = naUnidade.Analise.Categorias,
        RegraDeRecursoDaFase = naUnidade.RegraDeRecursoDaFase is { } regra
            ? ProjecaoDoProcessoSeletivo.ProjetarParametrosDoPrazo(regra.Parametros)
            : null,
        RegrasDeRecursoDaEtapa = DaEtapa(naUnidade.Etapa),
    };

    private static IReadOnlyList<RegraDeRecursoDaEtapaDto> DaEtapa(EtapaProcesso? etapa) => etapa is null
        ? []
        : [.. etapa.Recursos.Select(recurso => new RegraDeRecursoDaEtapaDto(
            etapa.Produtos.Single(produto => produto.Id == recurso.ProdutoAncoraId).AtoCodigo,
            ProjecaoDoProcessoSeletivo.ProjetarParametrosDoPrazo(recurso.Parametros)))];
}
