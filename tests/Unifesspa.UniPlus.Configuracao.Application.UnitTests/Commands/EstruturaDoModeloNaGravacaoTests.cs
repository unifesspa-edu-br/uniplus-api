namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;

public sealed class EstruturaDoModeloNaGravacaoTests
{
    private readonly CenarioDoHandlerDoModelo _cenario = new();

    [Theory]
    [InlineData("titulo", "conteudo.paginas[0].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido)]
    [InlineData("codigo", "conteudo.paginas[0].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido)]
    [InlineData("ordem", "conteudo.paginas[0].ordem", EstruturaFormularioErrorCodes.PaginaOrdemInvalida)]
    [InlineData("exibicao", "conteudo.paginas[0].exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido")]
    public async Task Criar_PaginaRecusadaESemRevisao_DevolveAmbas(string problema, string campo, string codigo)
    {
        ConteudoDoModeloInput conteudo = Conteudo() with { Paginas = [PaginaComProblema(problema)] };
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            (campo, codigo), ("conteudo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
        await _cenario.Repository.DidNotReceive().AdicionarAsync(Arg.Any<ModeloFormulario>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Criar_RevisaoComTituloVazio_RecusaApenasOTitulo()
    {
        ConteudoDoModeloInput conteudo = Conteudo() with { Paginas = [RevisaoSemTitulo()] };
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas[0].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido));
    }

    [Fact]
    public async Task Criar_ItemSemRotuloESemBloco_DevolveAmbas()
    {
        ConteudoDoModeloInput conteudo = Conteudo(ItemSemRotulo("CERTIFICADO", 0)) with { Paginas = [Secao()] };
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.itens[0].apresentacao.rotulo", "ItemFormulario.RotuloObrigatorio"),
            ("conteudo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
    }

    [Fact]
    public async Task Criar_ItemApontaPaginaNaoLida_NaoRecusaSecao()
    {
        PaginaDoFormularioInput secao = Secao() with { Exibicao = ExibicaoInvalida() };
        ConteudoDoModeloInput conteudo = Conteudo(Item("CERTIFICADO", 0)) with { Paginas = [secao, RevisaoComTitulo()] };
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas[0].exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Criar_ItemForaDeSecaoEOutraRecusa_DevolveTodas(bool semRevisao)
    {
        ConteudoDoModeloInput conteudo = Conteudo(ItemSemRotulo("CERTIFICADO", 0), Montar("DATA_NASCIMENTO", 1, "DATA").NaSecao(null).Construir());
        if (semRevisao) { conteudo = conteudo with { Paginas = [Secao()] }; }
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        (string?, string)[] esperado = semRevisao
            ? [("conteudo.itens[0].apresentacao.rotulo", "ItemFormulario.RotuloObrigatorio"), ("conteudo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente), ("conteudo.itens[1].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao)]
            : [("conteudo.itens[0].apresentacao.rotulo", "ItemFormulario.RotuloObrigatorio"), ("conteudo.itens[1].paginaCodigo", EstruturaFormularioErrorCodes.ItemForaDeSecao)];
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(esperado);
        await _cenario.Repository.DidNotReceive().AdicionarAsync(Arg.Any<ModeloFormulario>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Criar_ItensForaDaOrdemEOutraRecusa_DevolveTodas(bool semRevisao)
    {
        ConteudoDoModeloInput conteudo = ComItensForaDaOrdem(semRevisao);
        Result<Guid> resultado = await _cenario.CriarAsync(conteudo);
        (string?, string)[] esperado = semRevisao
            ? [("conteudo.itens[0].apresentacao.rotulo", "ItemFormulario.RotuloObrigatorio"), ("conteudo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente), ("conteudo.itens", EstruturaFormularioErrorCodes.ItemForaDaOrdemDasSecoes)]
            : [("conteudo.itens[0].apresentacao.rotulo", "ItemFormulario.RotuloObrigatorio"), ("conteudo.itens", EstruturaFormularioErrorCodes.ItemForaDaOrdemDasSecoes)];
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(esperado);
        await _cenario.Repository.DidNotReceive().AdicionarAsync(Arg.Any<ModeloFormulario>(), Arg.Any<CancellationToken>());
    }

    private static ConteudoDoModeloInput ComItensForaDaOrdem(bool semRevisao)
    {
        PaginaDoFormularioInput outra = EntradaDaPaginaDoFormularioDeTeste.Secao("OUTRA", 1).ComTitulo("Outra").Construir();
        PaginaDoFormularioInput revisao = RevisaoComTitulo() with { Ordem = 2 };
        return Conteudo(Montar("CERTIFICADO", 0).NaSecao("OUTRA").ComRotulo("").Construir(), Item("DATA_NASCIMENTO", 1, "DATA")) with
        { Paginas = semRevisao ? [Secao(), outra] : [Secao(), outra, revisao] };
    }

    [Fact]
    public async Task Criar_BlocoDesconhecido_AdiaAFaltaDoBloco()
    {
        PaginaDoFormularioInput pagina = RevisaoComTitulo() with { Bloco = "DESCONHECIDO" };
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo() with { Paginas = [pagina] });
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas[0].bloco", EstruturaFormularioErrorCodes.BlocoNaoAdmitido));
    }

    [Fact]
    public async Task Criar_CodigoNuloNaPagina_DevolveRecusasSemExcecao()
    {
        PaginaDoFormularioInput pagina = Secao() with { Codigo = null! };
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo(Item("CERTIFICADO", 0)) with { Paginas = [pagina] });
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas[0].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido),
            ("conteudo.paginas", EstruturaFormularioErrorCodes.BlocoExigidoAusente));
    }

    [Fact]
    public async Task Criar_PaginaNaoLidaECodigoRepetido_DevolveAmbasNasPosicoes()
    {
        PaginaDoFormularioInput primeira = Secao() with { Exibicao = ExibicaoInvalida() };
        PaginaDoFormularioInput repetida = Secao() with { Ordem = 1 };
        PaginaDoFormularioInput revisao = RevisaoComTitulo() with { Ordem = 2 };
        Result<Guid> resultado = await _cenario.CriarAsync(Conteudo() with { Paginas = [primeira, repetida, revisao] });
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("conteudo.paginas[0].exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("conteudo.paginas[1].codigo", EstruturaFormularioErrorCodes.PaginaCodigoDuplicado));
    }

    private static PaginaDoFormularioInput PaginaComProblema(string problema) => problema switch
    {
        "titulo" => Secao() with { Apresentacao = Secao().Apresentacao! with { Titulo = "" } },
        "codigo" => Secao() with { Codigo = "invalido" },
        "ordem" => Secao() with { Ordem = -1 },
        _ => Secao() with { Exibicao = ExibicaoInvalida() },
    };

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> ExibicaoInvalida() =>
        [[new CondicaoPrecondicaoInput("CERTIFICADO", "INVALIDO", JsonSerializer.SerializeToElement(true))]];

    private static PaginaDoFormularioInput Secao() => EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir();
    private static PaginaDoFormularioInput RevisaoComTitulo() => EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 1, "REVISAO_E_ACEITE").ComTitulo("Revisão").Construir();
    private static PaginaDoFormularioInput RevisaoSemTitulo() => RevisaoComTitulo() with { Apresentacao = RevisaoComTitulo().Apresentacao! with { Titulo = "" } };
}
