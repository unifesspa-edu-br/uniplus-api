namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;

public sealed class ConsultaDoConjuntoBasicoDoModeloTests
{
    [Fact]
    public async Task Obter_ModeloAntigo_DevolveConjuntoAtual()
    {
        ModeloFormulario modelo = ModeloComConteudoProprio();
        IModeloFormularioRepository repositorio = Substitute.For<IModeloFormularioRepository>();
        repositorio.ObterPorIdParaLeituraAsync(modelo.Id, Arg.Any<CancellationToken>()).Returns(modelo);
        Result<ModeloFormularioDto> resultado = await ObterModeloFormularioQueryHandler.Handle(
            new(modelo.Id), repositorio, Dados(), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        ConferirConteudo(resultado.Value!.Conteudo);
    }

    [Fact]
    public async Task Listar_ModeloAntigo_DevolveConjuntoAtual()
    {
        ModeloFormulario modelo = ModeloComConteudoProprio();
        ModeloFormulario outro = ModeloDeOutraFase();
        IModeloFormularioRepository repositorio = Substitute.For<IModeloFormularioRepository>();
        repositorio.ListarPaginadoAsync(default, default, default, default, default!, default).ReturnsForAnyArgs(
            ((IReadOnlyList<ModeloFormulario>)[modelo, outro], ((string SortKey, Guid Id)?)null, ((string SortKey, Guid Id)?)null));
        ListarModelosFormularioResult resultado = await ListarModelosFormularioQueryHandler.Handle(
            new(null, null, 20, PaginationDirection.Next, null, null, null), repositorio, Dados(), CancellationToken.None);
        ConferirConteudo(resultado.Items.Single(i => i.Id == modelo.Id).Conteudo);
        resultado.Items.Single(i => i.Id == outro.Id).Conteudo.Should().BeEquivalentTo(
            outro.Conteudo.ToDto(new QuantidadesDosDadosCitados(new Dictionary<string, QuantidadeDeValores>(StringComparer.Ordinal))));
    }

    private static ModeloFormulario ModeloComConteudoProprio()
    {
        ConteudoDoModelo conteudo = ConteudoComPartesProprias(ModeloDeInscricaoAntigo().Conteudo);
        Result<ModeloFormulario> resultado = ModeloFormulario.Criar("MODELO_PROPRIO", new("Modelo", null, null), new(true, true), conteudo,
            new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal));
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
        return resultado.Value!;
    }

    private static ConteudoDoModelo ConteudoComPartesProprias(ConteudoDoModelo antigo)
    {
        PaginaDoModelo pagina = new("DADOS", 1, TipoPaginaFormulario.Secao, null, "Dados", null, null, null);
        ItemDoModelo primeiro = ItemAntigo("PRIMEIRO", 30, []) with { PaginaCodigo = "DADOS" };
        ItemDoModelo segundo = ItemAntigo("SEGUNDO", 20, []) with { PaginaCodigo = "DADOS" };
        GrupoDoModelo grupo = new("GRUPO", 40, "DADOS", "Grupo", new OcorrenciasDoGrupo(1, null, false),
            new ExibicaoEObrigatoriedade(null, Obrigatoriedade.Nunca), [primeiro with { DadoCodigo = "CAMPO_GRUPO", PaginaCodigo = null }]);
        return antigo with
        {
            Itens = [.. antigo.Itens, primeiro, segundo],
            Grupos = [grupo, grupo with { Codigo = "OUTRO", Ordem = 35, Subitens = [primeiro with { DadoCodigo = "CAMPO_OUTRO", PaginaCodigo = null }] }],
            Paginas = [pagina, antigo.Paginas[0], antigo.Paginas[1] with { Ordem = 2 }]
        };
    }

    private static void ConferirConteudo(ConteudoDoModeloDto conteudo)
    {
        ConferirConjunto([.. conteudo.Itens.Take(ConjuntoBasicoDaInscricao.Itens.Count)]);
        conteudo.Itens.Select(static i => i.Ordem).Should().BeInAscendingOrder();
        conteudo.Itens.TakeLast(2).Select(static i => i.DadoCodigo).Should().Equal("SEGUNDO", "PRIMEIRO");
        conteudo.Grupos.Select(static g => g.Codigo).Should().Equal("OUTRO", "GRUPO");
        conteudo.Grupos.Select(static g => g.Ordem).Should().BeInAscendingOrder();
        conteudo.Paginas.Select(static p => p.Ordem).Should().BeInAscendingOrder();
        conteudo.Paginas[0].Codigo.Should().Be(ConjuntoBasicoDaInscricao.CodigoDaSecao);
    }

    private static IDadoCandidatoRepository Dados()
    {
        IDadoCandidatoRepository dados = Substitute.For<IDadoCandidatoRepository>();
        dados.ListarQuantidadesPorCodigoAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(c => ((IReadOnlyCollection<string>)c[0]).ToDictionary(static codigo => codigo, static _ => QuantidadeDeValores.ValorUnico, StringComparer.Ordinal));
        return dados;
    }

    internal static ModeloFormulario ModeloDeInscricaoAntigo() => CriarModelo(new(true, true));

    private static ModeloFormulario ModeloDeOutraFase() => CriarModelo(new(false, true));

    private static ModeloFormulario CriarModelo(DeclaracaoDoFormulario declaracao)
    {
        PaginaDoModelo secao = new(ConjuntoBasicoDaInscricao.CodigoDaSecao, 0, TipoPaginaFormulario.Secao, null, "Dados antigos", null, null, null);
        PaginaDoModelo revisao = new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite, "Revisão", null, null, null);
        Result<ModeloFormulario> resultado = ModeloFormulario.Criar("MODELO_TESTE", new("Modelo", null, null), declaracao,
            new ConteudoDoModelo("Modelo", [secao, revisao], ItensAntigos(), [], [], []), new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal));
        resultado.IsSuccess.Should().BeTrue();
        return resultado.Value!;
    }

    private static ItemDoModelo[] ItensAntigos() =>
    [
        ItemAntigo("DOCUMENTO_IDENTIFICACAO", 0, [new OpcoesPermitidas([new OpcoesCondicionadas(null, ["RG", "CNH"])])]),
        ItemAntigo("DATA_NASCIMENTO", 1, []),
        ItemAntigo("CNH_NUMERO", 2, []),
    ];

    private static ItemDoModelo ItemAntigo(string codigo, int ordem, IReadOnlyList<RestricaoValor> restricoes) =>
        new(codigo, ordem, ConjuntoBasicoDaInscricao.CodigoDaSecao, new ApresentacaoDoCampo("Rótulo antigo", TipoDeCampo.EscolhaUnica),
            null, new RegrasDoCampo(null, Obrigatoriedade.Sempre, restricoes));

    private static void ConferirConjunto(IReadOnlyList<ItemDoModeloDto> itens)
    {
        itens.Select(static i => (i.DadoCodigo, i.Ordem, i.Apresentacao.Rotulo)).Should().Equal(
            ConjuntoBasicoDaInscricao.Itens.Select(static i => (i.DadoCodigo!, i.Ordem!.Value, i.Apresentacao!.Rotulo!)));
        itens.Select(static i => i.Ordem).Should().Equal(Enumerable.Range(0, ConjuntoBasicoDaInscricao.Itens.Count));
        itens.Single(static i => i.DadoCodigo == ConjuntoBasicoDaInscricao.DocumentoDeIdentificacao).Regras.Restricoes
            .Single().Entradas!.Single().Valores.Should().BeEquivalentTo("RG", "CIN");
    }
}
