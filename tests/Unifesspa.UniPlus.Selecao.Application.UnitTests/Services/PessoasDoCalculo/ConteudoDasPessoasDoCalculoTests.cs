namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.PessoasDoCalculo;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Pagination;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>O que a lista diz de cada pessoa, quem cada filtro traz e a volta de uma página à outra.</summary>
public sealed class ConteudoDasPessoasDoCalculoTests
{
    private static readonly DecisoesDeAcessoDeTeste Conta = ConsultaDasPessoasDoCalculoTests.Conta(identificadores: true, sensiveis: true);
    private readonly CenarioDasPessoasDoCalculo _cenario = new();

    [Fact(DisplayName = "A lista vem pela posição no curso, com quem foi eliminado no fim, e diz como cada pessoa ficou")]
    public async Task ListarAsync_OrdemESituacao()
    {
        IReadOnlyList<PessoaDoCalculoDto> pessoas = await PessoasAsync(_cenario);

        pessoas.Select(static pessoa => (pessoa.InscricaoId, pessoa.Posicao, pessoa.Situacao!.Codigo)).Should().Equal(
            (_cenario.Ids[0], 1, "CLASSIFICADA"), (_cenario.Ids[1], 2, "CLASSIFICADA"), (_cenario.Ids[2], 3, "CLASSIFICADA"),
            (_cenario.Ids[3], 4, "CLASSIFICADA"), (_cenario.Ids[4], 5, "LISTA_DE_ESPERA"), (_cenario.Ids[5], null, "ELIMINADA"));
        (pessoas[0].NotaFinal, pessoas[0].NotaSemAcrescimo, pessoas[0].AcrescimoAplicado).Should().Be((805m, 700m, true));
        (pessoas[5].NotaFinal, pessoas[5].NotaSemAcrescimo, pessoas[5].AcrescimoAplicado).Should().Be((null, null, null));
    }

    [Fact(DisplayName = "As modalidades e as colocações vêm na ordem de ocupação do edital, e a vaga diz se foi remanejada")]
    public async Task ListarAsync_ModalidadesEVaga()
    {
        IReadOnlyList<PessoaDoCalculoDto> pessoas = await PessoasAsync(_cenario);

        pessoas[3].Modalidades!.Select(static modalidade => modalidade.Codigo).Should().Equal("LI_EP", "AC");
        pessoas[3].Modalidades![1].Nome.Should().Be("Ampla concorrência");
        (pessoas[3].Vaga!.ModalidadeDaVaga.Codigo, pessoas[3].Vaga!.ModalidadeUtilizada.Codigo, pessoas[3].Vaga!.Remanejada).Should().Be(("LB_Q", "LI_EP", true));
        pessoas[0].Vaga!.Remanejada.Should().BeFalse();
        pessoas[4].Vaga.Should().BeNull();
        pessoas[4].ColocacoesNaListaDeEspera!.Select(static item => (item.Modalidade.Codigo, item.Colocacao)).Should().Equal(("LI_EP", 1), ("AC", 1));
    }

    [Fact(DisplayName = "O desempate diz o critério do edital, com a área só quando ele compara as áreas, e é nulo quando foi a nota que decidiu")]
    public async Task ListarAsync_Desempate()
    {
        IReadOnlyList<PessoaDoCalculoDto> pessoas = await PessoasAsync(_cenario);

        pessoas[3].Desempate.Should().Be(new DesempateDaPessoaDto("DESEMPATE_MAIOR_NOTA_AREA_ENEM", "Prioriza a maior nota por área do ENEM",
            new("MATEMATICA", "Matemática e suas Tecnologias")));
        pessoas[4].Desempate.Should().Be(new DesempateDaPessoaDto("DESEMPATE_MAIOR_IDADE", "Prioriza a maior idade", null));
        pessoas.Where((_, posicao) => posicao is not (3 or 4)).Should().OnlyContain(static pessoa => pessoa.Desempate == null);
    }

    [Fact(DisplayName = "O desempate é o mesmo quando o filtro esconde a pessoa da posição anterior")]
    public async Task ListarAsync_DesempateComFiltro()
    {
        IReadOnlyList<PessoaDoCalculoDto> pessoas = await PessoasAsync(_cenario, new(SituacaoNoCurso.ListaDeEspera, null, false));

        pessoas.Should().ContainSingle().Which.Desempate!.Codigo.Should().Be("DESEMPATE_MAIOR_IDADE");
    }

    [Fact(DisplayName = "Quem foi eliminado tem as causas de cada edição, com a falta em dia de prova primeiro; quem não foi, nenhuma")]
    public async Task ListarAsync_CausasDaEliminacao()
    {
        IReadOnlyList<PessoaDoCalculoDto> pessoas = await PessoasAsync(_cenario);

        pessoas[5].CausasDaEliminacao.Should().BeEquivalentTo(new EliminacaoNaEdicaoDto[]
        {
            new("2024", true,
            [
                new("ELIMINACAO_FALTA_EM_DIA_DE_PROVA_ENEM", "Elimina quem falta a um dia de prova do ENEM", "Falta em dia de prova do ENEM"),
                new("ELIMINACAO_CORTE_EM_AREA", "Elimina quem fica abaixo do mínimo numa área do ENEM", "Nota abaixo de 400 em Redação"),
            ]),
            new("2025", false, [new("SEM_RESULTADO", "Sem resultado no INEP", "Sem resultado no INEP")]),
        }, static opcoes => opcoes.WithStrictOrdering());
        pessoas.Take(5).Should().OnlyContain(static pessoa => pessoa.CausasDaEliminacao.Count == 0);
    }

    [Fact(DisplayName = "No cálculo que parou por empate, quem empatou disputa a vaga e ninguém tem colocação na lista de espera")]
    public async Task ListarAsync_CalculoInterrompido()
    {
        CenarioDasPessoasDoCalculo interrompido = new(ResultadosDaClassificacaoDeTeste.Interrompida, ResultadosDaClassificacaoDeTeste.InscricoesDaInterrompida);

        IReadOnlyList<PessoaDoCalculoDto> pessoas = await PessoasAsync(interrompido);

        pessoas.Select(static pessoa => (pessoa.Situacao!.Codigo, pessoa.EmpateSemCriterio, pessoa.ColocacoesNaListaDeEspera!.Count))
            .Should().Equal(("EM_DISPUTA", 1, 0), ("EM_DISPUTA", 1, 0));
    }

    [Theory(DisplayName = "Cada filtro traz só quem ele pede, e a modalidade vale pela concorrência, com ou sem vaga")]
    [InlineData(SituacaoNoCurso.Classificada, null, false, new[] { 0, 1, 2, 3 })]
    [InlineData(SituacaoNoCurso.ListaDeEspera, null, false, new[] { 4 })]
    [InlineData(SituacaoNoCurso.Eliminada, null, false, new[] { 5 })]
    [InlineData(SituacaoNoCurso.EmDisputa, null, false, new int[0])]
    [InlineData(null, "LI_EP", false, new[] { 1, 2, 3, 4 })]
    [InlineData(null, "LB_Q", false, new int[0])]
    [InlineData(null, "FORA_DO_CURSO", false, new int[0])]
    [InlineData(null, null, true, new[] { 3 })]
    [InlineData(SituacaoNoCurso.Classificada, "LI_EP", false, new[] { 1, 2, 3 })]
    [InlineData(SituacaoNoCurso.ListaDeEspera, "AC", false, new[] { 4 })]
    public async Task ListarAsync_Filtros(SituacaoNoCurso? situacao, string? modalidade, bool remanejadas, int[] esperadas) =>
        (await PessoasAsync(_cenario, new(situacao, modalidade, remanejadas))).Select(static pessoa => pessoa.InscricaoId)
            .Should().Equal(esperadas.Select(posicao => _cenario.Ids[posicao]));

    [Fact(DisplayName = "As páginas seguintes completam a lista, e a volta traz a mesma página")]
    public async Task ListarAsync_IdaEVolta()
    {
        PaginaDasPessoasDoCalculo primeira = await PaginaAsync(null, PaginationDirection.Next);
        PaginaDasPessoasDoCalculo segunda = await PaginaAsync(primeira.Proximo, PaginationDirection.Next);
        PaginaDasPessoasDoCalculo volta = await PaginaAsync(segunda.Anterior, PaginationDirection.Prev);

        primeira.Itens.Concat(segunda.Itens).Select(static pessoa => pessoa.InscricaoId).Should().Equal(_cenario.Ids);
        volta.Itens.Select(static pessoa => pessoa.InscricaoId).Should().Equal(primeira.Itens.Select(static pessoa => pessoa.InscricaoId));
        (primeira.Total, primeira.Anterior, segunda.Proximo, volta.Anterior).Should().Be((6, null, null, null));
    }

    [Theory(DisplayName = "A continuação de uma página não serve a outro filtro")]
    [InlineData(SituacaoNoCurso.Classificada, null, false)]
    [InlineData(null, "AC", false)]
    [InlineData(null, null, true)]
    public async Task ListarAsync_ContinuacaoComOutroFiltro_Recusada(SituacaoNoCurso? situacao, string? modalidade, bool remanejadas)
    {
        PaginaDasPessoasDoCalculo primeira = await PaginaAsync(null, PaginationDirection.Next);

        Func<Task> continuar = () => PaginaAsync(primeira.Proximo, PaginationDirection.Next, new(situacao, modalidade, remanejadas));

        await continuar.Should().ThrowAsync<CursorAnchorMismatchException>();
    }

    private static async Task<IReadOnlyList<PessoaDoCalculoDto>> PessoasAsync(CenarioDasPessoasDoCalculo cenario, FiltroDasPessoasDoCalculo? filtro = null) =>
        (await cenario.ListarAsync(Conta, filtro)).Value!.Itens;

    private async Task<PaginaDasPessoasDoCalculo> PaginaAsync((string SortKey, Guid Id)? de, PaginationDirection direcao, FiltroDasPessoasDoCalculo? filtro = null)
    {
        Result<PaginaDasPessoasDoCalculo> resultado = await _cenario.ListarAsync(Conta, filtro, new PedidoDaPaginaEmMemoria(de?.Id, de?.SortKey, 3, direcao));
        return resultado.Value!;
    }
}
