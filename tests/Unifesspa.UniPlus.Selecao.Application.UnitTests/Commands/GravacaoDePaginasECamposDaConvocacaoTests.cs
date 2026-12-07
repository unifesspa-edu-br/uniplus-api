namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;
using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDosTermosDaConvocacao;

public sealed class GravacaoDePaginasECamposDaConvocacaoTests
{
    [Theory]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, true, "MODALIDADE_CONVOCACAO")]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, false, "MODALIDADE_CONVOCACAO")]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao, true, "MODALIDADE_CONVOCACAO")]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao, false, "MODALIDADE_CONVOCACAO")]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, true, "INEXISTENTE")]
    [InlineData(PapelDoFormularioDeTeste.Inscricao, false, "INEXISTENTE")]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao, true, "INEXISTENTE")]
    [InlineData(PapelDoFormularioDeTeste.Habilitacao, false, "INEXISTENTE")]
    public async Task GravarEAplicarModelo_MesmaPaginaOuCampo_ProduzemMesmoResultado(PapelDoFormularioDeTeste papel, bool pagina, string dado)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        ModeloFormularioView inicial = Modelo(papel, [Item("CERTIFICADO", 0)]);
        (await cenario.AplicarAsync(papel, inicial)).IsSuccess.Should().BeTrue();
        ModeloFormularioView modelo = ComCitacao(inicial, pagina, dado);
        Result direto = await Gravar(cenario, papel, pagina, modelo);
        Result<AplicacaoDeModeloDto> aplicado = await cenario.AplicarAsync(papel, modelo);
        direto.IsSuccess.Should().Be(papel == PapelDoFormularioDeTeste.Habilitacao && dado == "MODALIDADE_CONVOCACAO");
        direto.IsSuccess.Should().Be(aplicado.IsSuccess);
        if (papel == PapelDoFormularioDeTeste.Inscricao && !pagina && dado == "MODALIDADE_CONVOCACAO")
            direto.Errors.Should().Contain(e => e.Field == "itens[0].regras.exibicao[0][0].dado");
        if (dado != "INEXISTENTE") CompararRecusas(direto, aplicado);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Gravar_CitacaoELeituraRecusamMesmaPosicao_ApontamMesmoCampo(bool pagina)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        ModeloFormularioView inicial = Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0)]);
        (await cenario.AplicarAsync(PapelDoFormularioDeTeste.Inscricao, inicial)).IsSuccess.Should().BeTrue();
        Result citacao = await Gravar(cenario, PapelDoFormularioDeTeste.Inscricao, pagina, ComCitacao(inicial, pagina, "MODALIDADE_CONVOCACAO"));
        Result leitura = await Gravar(cenario, PapelDoFormularioDeTeste.Inscricao, pagina, ComCitacao(inicial, pagina, ""));
        citacao.Errors.Single(e => e.Error.Code == "GrafoFormulario.CitaDadoPosterior").Field
            .Should().Be(leitura.Errors.Single(e => e.Error.Code == "CondicaoDnf.DadoObrigatorio").Field);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InscricaoComModalidadeNaoOfertadaEPosterior_RecusaValorUmaVez(bool pagina)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        ModeloFormularioView inicial = Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0)]);
        (await cenario.AplicarAsync(PapelDoFormularioDeTeste.Inscricao, inicial)).IsSuccess.Should().BeTrue();
        ModeloFormularioView modelo = ComCitacao(inicial, pagina, "MODALIDADE_CONVOCACAO", "AC_PCD");
        Result resultado = await Gravar(cenario, PapelDoFormularioDeTeste.Inscricao, pagina, modelo);
        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(pagina
            ? [("paginas[0].exibicao[0][0].valor", "PredicadoDnf.ValorForaDoDominio"), ("paginas[0].exibicao[0][0].dado", "GrafoFormulario.CitaDadoPosterior")]
            : [("itens[0].regras.exibicao[0][0].valor", "PredicadoDnf.ValorForaDoDominio"), ("itens[0].regras.exibicao[0][0].dado", "GrafoFormulario.CitaDadoPosterior")]);
    }

    [Fact]
    public async Task ReconferirConjuntoBasico_ItemDoAutorCitaModalidadeJaCalculada_Aceita()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = Cenario();
        cenario.FaseDoCronograma("RESULTADO_FINAL", "INSCRICAO", "HABILITACAO");
        ModeloFormularioView inicial = Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0)]);
        ModeloFormularioView modelo = ComCitacao(inicial, false, "MODALIDADE_CONVOCACAO");
        (await cenario.AplicarAsync(PapelDoFormularioDeTeste.Inscricao, modelo)).IsSuccess.Should().BeTrue();
        TornarConjuntoAntigo(cenario);
        ConjuntoBasicoReconferido conferido = ReconferenciaDoConjuntoBasico.Reconferir(cenario.Processo,
            ContextoDoCatalogo.De(cenario.Processo, CatalogoDoConjuntoBasico.Com(cenario.Catalogo)), null);
        conferido.Conjunto.Should().NotBeNull();
        conferido.Recusas.Should().BeEmpty();
    }

    private static void TornarConjuntoAntigo(CenarioDaAplicacaoDoModeloDeFormulario cenario)
    {
        DadoColetado nome = cenario.Processo.DadosColetados.Single(static dado => dado.DadoCodigo == "NOME_SOCIAL");
        DadoColetado antigo = DadoColetadoDeTeste.Como(nome).ComAjuda("Ajuda antiga").Construir();
        DadoColetado[] itens = [.. cenario.Processo.DadosColetados.Where(static dado => dado.DadoCodigo != "NOME_SOCIAL"), antigo];
        CatalogoDosDadosCitados catalogo = CatalogoDosDadosCitadosDoVivo.De(CatalogoDoConjuntoBasico.Com(cenario.Catalogo));
        cenario.Processo.DefinirDadosColetados(FormularioDeTeste.FormularioDaInscricao, itens, catalogo).IsSuccess.Should().BeTrue();
    }

    private static void CompararRecusas(Result direto, Result<AplicacaoDeModeloDto> aplicado)
    {
        foreach (FieldError erro in direto.Errors)
            aplicado.Errors.Should().Contain(outro => outro.Error.Code == erro.Error.Code && outro.Error.Message.StartsWith(erro.Error.Message, StringComparison.Ordinal));
        aplicado.Errors.Should().HaveCount(direto.Errors.Count);
    }

    private static ModeloFormularioView ComCitacao(ModeloFormularioView modelo, bool pagina, string dado, string valor = "AC")
    {
        CondicaoPrecondicaoInput condicao = new(dado, "IGUAL", JsonSerializer.SerializeToElement(valor));
        if (!pagina) return modelo with { Conteudo = modelo.Conteudo with { Itens = [ItemQueCita(Item("CERTIFICADO", 0), dado, "IGUAL", valor)] } };
        IReadOnlyList<PaginaDoFormularioInput>? paginas = modelo.Conteudo.Paginas;
        Assert.NotNull(paginas);
        PaginaDoFormularioInput secao = paginas[0] with { Exibicao = [[condicao]] };
        return modelo with { Conteudo = modelo.Conteudo with { Paginas = [secao, paginas[1]] } };
    }

    private static Task<Result> Gravar(CenarioDaAplicacaoDoModeloDeFormulario cenario, PapelDoFormularioDeTeste papel, bool pagina, ModeloFormularioView modelo)
    {
        IProcessoSeletivoRepository repositorio = Substitute.For<IProcessoSeletivoRepository>();
        repositorio.ObterParaMutacaoAsync(cenario.Processo.Id, Arg.Any<CancellationToken>()).Returns(cenario.Processo);
        string codigo = FormularioDeTeste.CodigoDoPapel(papel).Valor;
        FormularioProcesso? formulario = cenario.Processo.FormularioDe(papel);
        Assert.NotNull(formulario);
        return pagina
            ? DefinirFormularioCommandHandler.Handle(new(cenario.Processo.Id, codigo, formulario.FaseId, null, true, modelo.Conteudo.Paginas), repositorio, cenario.Dados, cenario.Modalidades, cenario.UnitOfWork, CancellationToken.None)
            : DefinirDadosColetadosCommandHandler.Handle(new(cenario.Processo.Id, codigo, modelo.Conteudo.Itens), repositorio, cenario.Dados, cenario.Modalidades, cenario.UnitOfWork, CancellationToken.None);
    }
}
