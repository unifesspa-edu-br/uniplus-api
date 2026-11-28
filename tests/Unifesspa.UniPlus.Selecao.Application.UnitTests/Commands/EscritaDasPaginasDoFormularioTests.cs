namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>A leitura das paginas do formulário do processo: tipo e bloco são lidos antes de a pagina ser montada.</summary>
public sealed class EscritaDasPaginasDoFormularioTests
{
    [Fact(DisplayName = "A seção sem bloco e o bloco de sistema com o código do bloco são lidos como paginas")]
    public void Ler_SecaoEBlocoDeSistema_MontaAsPaginas()
    {
        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler(
        [
            EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS", 0).Construir(),
            EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 1, "REVISAO_E_ACEITE").Construir(),
        ]);

        lidas.Erros.Should().BeEmpty();
        lidas.Montadas.Select(static e => (e.Tipo, e.Bloco)).Should().Equal(
            (TipoPaginaFormulario.Secao, (BlocoSistema?)null), (TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite));
    }

    [Fact(DisplayName = "O tipo e o bloco que não são códigos do contrato são recusados nos próprios campos, uma vez cada, e a pagina não é montada")]
    public void Ler_TipoEBlocoDesconhecidos_RecusaCadaCampoSemMontarAPagina()
    {
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS", 0).Construir() with { Tipo = "secao", Bloco = "RODAPE" };

        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler([pagina]);

        lidas.PorPosicao.Should().ContainSingle().Which.Should().BeNull();
        lidas.Montadas.Should().BeEmpty();
        lidas.Erros.Select(static e => (e.Field!, e.Error.Code)).Should().Equal(
            ("paginas[0].tipo", EstruturaFormularioErrorCodes.TipoDePaginaObrigatorio),
            ("paginas[0].bloco", EstruturaFormularioErrorCodes.BlocoNaoAdmitido));
    }

    [Fact(DisplayName = "A pagina com tipo e bloco lidos mas com forma inválida é recusada pela forma, no caminho da pagina")]
    public void Ler_FormaInvalidaDaPagina_RecusaPelaForma()
    {
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao(string.Empty, 0).ComTitulo("Dados").Construir();

        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler([pagina]);

        lidas.PorPosicao.Should().ContainSingle().Which.Should().BeNull();
        lidas.Montadas.Should().BeEmpty();
        lidas.Erros.Select(static e => (e.Field!, e.Error.Code)).Should().Equal(("paginas[0].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido));
    }

    [Fact(DisplayName = "A página recusada mantém a posição nula e as montadas não a incluem")]
    public void Ler_PaginaRecusadaNoMeio_MantemAPosicaoENaoEntraNasMontadas()
    {
        PaginaDoFormularioInput recusada = EntradaDaPaginaDoFormularioDeTeste.Secao("MEIO", 1).Construir() with { Tipo = "secao" };

        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler(
        [
            EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS", 0).Construir(),
            recusada,
            EntradaDaPaginaDoFormularioDeTeste.Secao("FIM", 2).Construir(),
        ]);

        lidas.PorPosicao.Select(static p => p?.Codigo).Should().Equal("DADOS", null, "FIM");
        lidas.Montadas.Select(static p => p.Codigo).Should().Equal("DADOS", "FIM");
    }

    private const string Tipo = "paginas[0].tipo";
    private const string Bloco = "paginas[0].bloco";
    private const string TipoRecusado = EstruturaFormularioErrorCodes.TipoDePaginaObrigatorio;
    private const string BlocoRecusado = EstruturaFormularioErrorCodes.BlocoNaoAdmitido;
    private const string Exibicao = "paginas[0].exibicao";

    private static PaginaDoFormularioInput ComTipoRecusado(EntradaDaPaginaDoFormularioDeTeste entrada) => entrada.Construir() with { Tipo = "secao" };

    private static PaginaDoFormularioInput ComBlocoRecusado(EntradaDaPaginaDoFormularioDeTeste entrada) => entrada.Construir() with { Bloco = "RODAPE" };

    private static IReadOnlyList<(string Campo, string Codigo)> Recusas(params PaginaDoFormularioInput[] entradas) =>
        [.. EscritaDasPaginasDoFormulario.Ler(entradas).Erros.Select(static e => (e.Field!, e.Error.Code))];

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> ExibidaQuandoBemFormada() =>
        [[new CondicaoPrecondicaoInput("BAIXA_RENDA", "IGUAL", JsonSerializer.SerializeToElement(true))]];

    [Theory(DisplayName = "Com o tipo recusado, a forma da própria página é conferida e as recusas saem juntas, o tipo primeiro")]
    [InlineData("codigo_ruim", 0, "paginas[0].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido)]
    [InlineData("DADOS", -1, "paginas[0].ordem", EstruturaFormularioErrorCodes.PaginaOrdemInvalida)]
    public void Ler_TipoRecusadoEFormaInvalida_SaemJuntas(string codigo, int ordem, string campo, string codigoDoErro)
    {
        IReadOnlyList<(string Campo, string Codigo)> recusas = Recusas(ComTipoRecusado(EntradaDaPaginaDoFormularioDeTeste.Secao(codigo, ordem).ComTitulo("Dados")));

        recusas.Should().Equal((Tipo, TipoRecusado), (campo, codigoDoErro));
    }

    [Fact(DisplayName = "Com só o tipo recusado, sai uma única recusa, a mesma de antes")]
    public void Ler_SoOTipoRecusado_UmaRecusa() =>
        Recusas(ComTipoRecusado(EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados"))).Should().Equal((Tipo, TipoRecusado));

    [Fact(DisplayName = "Com só o bloco recusado, sai uma única recusa, a mesma de antes")]
    public void Ler_SoOBlocoRecusado_UmaRecusa() =>
        Recusas(ComBlocoRecusado(EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados"))).Should().Equal((Bloco, BlocoRecusado));

    [Fact(DisplayName = "Com o bloco recusado e o título em branco, as duas recusas saem juntas, o bloco primeiro")]
    public void Ler_BlocoRecusadoETituloEmBranco_SaemJuntas() =>
        Recusas(ComBlocoRecusado(EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo(" "))).Should().Equal(
            (Bloco, BlocoRecusado), ("paginas[0].apresentacao.titulo", EstruturaFormularioErrorCodes.PaginaTituloInvalido));

    [Fact(DisplayName = "Com o bloco recusado, a descrição e o aviso acima do limite saem juntos, na ordem da forma")]
    public void Ler_BlocoRecusadoETextosLongos_SaemJuntos() =>
        Recusas(ComBlocoRecusado(EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados")
            .ComDescricao(new string('d', 2001)).ComAviso(new string('a', 2001)))).Should().Equal(
            (Bloco, BlocoRecusado),
            ("paginas[0].apresentacao.descricao", EstruturaFormularioErrorCodes.PaginaTextoTamanho),
            ("paginas[0].apresentacao.aviso", EstruturaFormularioErrorCodes.PaginaTextoTamanho));

    [Fact(DisplayName = "Com o tipo recusado e a exibição bem formada, só o tipo é recusado")]
    public void Ler_TipoRecusadoComExibicao_NaoConfereExibicaoForaDeSecao() =>
        Recusas(ComTipoRecusado(EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").ExibidaQuando(ExibidaQuandoBemFormada())))
            .Should().Equal((Tipo, TipoRecusado));

    [Fact(DisplayName = "Com o bloco recusado, o tipo bloco válido e a exibição, o bloco e a exibição fora de seção saem nessa ordem")]
    public void Ler_BlocoRecusadoComExibicao_ConfereExibicaoForaDeSecao() =>
        Recusas(ComBlocoRecusado(EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 0, "REVISAO_E_ACEITE").ExibidaQuando(ExibidaQuandoBemFormada())))
            .Should().Equal((Bloco, BlocoRecusado), (Exibicao, EstruturaFormularioErrorCodes.ExibicaoForaDeSecao));

    private static readonly IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> ExibicaoMalformada = [[]];

    private const string CondicaoMalformada = "ClausulaDnf.ClausulaVazia";

    [Fact(DisplayName = "O bloco de sistema com a exibição malformada recusa a condição e a exibição fora de seção, nessa ordem, e a página não é montada")]
    public void Ler_BlocoDeSistemaComExibicaoMalformada_RecusaAsDuasSemMontarAPagina()
    {
        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler(
            [EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 0, "REVISAO_E_ACEITE").ExibidaQuando(ExibicaoMalformada).Construir()]);

        lidas.Erros.Select(static e => (e.Field!, e.Error.Code)).Should().Equal(
            ("paginas[0].exibicao[0]", CondicaoMalformada), (Exibicao, EstruturaFormularioErrorCodes.ExibicaoForaDeSecao));
        lidas.PorPosicao.Should().ContainSingle().Which.Should().BeNull();
    }

    [Fact(DisplayName = "A seção com a exibição malformada recusa só a condição")]
    public void Ler_SecaoComExibicaoMalformada_RecusaSoACondicao() =>
        Recusas(EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").ExibidaQuando(ExibicaoMalformada).Construir())
            .Should().Equal(("paginas[0].exibicao[0]", CondicaoMalformada));

    [Fact(DisplayName = "O bloco de sistema sem exibição ou com a lista vazia não recusa exibição fora de seção")]
    public void Ler_BlocoDeSistemaSemExibicao_NaoRecusa()
    {
        PaginaDoFormularioInput semExibicao = EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 0, "REVISAO_E_ACEITE").Construir();

        Recusas(semExibicao, semExibicao with { Codigo = "REVISAO_DOIS", Ordem = 1, Exibicao = [] }).Should().BeEmpty();
    }

    [Fact(DisplayName = "O bloco de sistema com a exibição bem formada recusa a exibição fora de seção sem repetir a condição")]
    public void Ler_BlocoDeSistemaComExibicaoBemFormada_RecusaExibicaoForaDeSecao() =>
        Recusas(EntradaDaPaginaDoFormularioDeTeste.BlocoDeSistema("REVISAO", 0, "REVISAO_E_ACEITE").ExibidaQuando(ExibidaQuandoBemFormada()).Construir())
            .Should().Equal((Exibicao, EstruturaFormularioErrorCodes.ExibicaoForaDeSecao));

    [Fact(DisplayName = "A posição da recusa é a da página no pedido, e as páginas recusadas ficam fora das lidas")]
    public void Ler_DuasPaginasRecusadas_UsaAPosicaoDoPedido()
    {
        PaginasDoFormularioLidas lidas = EscritaDasPaginasDoFormulario.Ler(
        [
            ComTipoRecusado(EntradaDaPaginaDoFormularioDeTeste.Secao("UM", 0).ComTitulo("Um")),
            ComTipoRecusado(EntradaDaPaginaDoFormularioDeTeste.Secao("codigo_ruim", 1).ComTitulo("Dois")),
        ]);

        lidas.Erros.Select(static e => (e.Field!, e.Error.Code)).Should().Equal(
            (Tipo, TipoRecusado), ("paginas[1].tipo", TipoRecusado), ("paginas[1].codigo", EstruturaFormularioErrorCodes.PaginaCodigoInvalido));
        lidas.PorPosicao.Should().OnlyContain(static p => p == null);
        lidas.Montadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "As recusas da forma com o tipo recusado não repetem o que foi escrito no pedido")]
    public void Ler_TipoRecusadoEFormaInvalida_NaoRepeteOValorDoPedido()
    {
        PaginaDoFormularioInput pagina = ComTipoRecusado(EntradaDaPaginaDoFormularioDeTeste.Secao("codigo_secreto", -7).ComTitulo(" ").ComAviso(new string('x', 2001)));

        IReadOnlyList<FieldError> erros = EscritaDasPaginasDoFormulario.Ler([pagina]).Erros;

        erros.Select(static e => (e.Field!, e.Error.Code)).Should().OnlyHaveUniqueItems();
        erros.Should().HaveCount(5);
        foreach (FieldError erro in erros)
        {
            (erro.Field + erro.Error.Message).Should().NotContainAny("codigo_secreto", "-7", "xxxx");
        }
    }
}
