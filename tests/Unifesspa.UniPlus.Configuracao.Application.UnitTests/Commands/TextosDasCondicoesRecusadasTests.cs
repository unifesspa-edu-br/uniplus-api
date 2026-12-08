namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;
using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.RecusasParaTeste;

public sealed class TextosDasCondicoesRecusadasTests
{
    [Fact]
    public void Ler_ExibicaoComOperadorInvalidoETextoNaoGravavel_RecusaAmbos()
    {
        DadoColetadoInput item = Montar("CERTIFICADO", 0)
            .ExibidoQuando([[new CondicaoPrecondicaoInput("DADO", "XPTO", JsonSerializer.SerializeToElement("v\0"))]])
            .Construir();

        DaLeitura(Conteudo(item)).Should().Equal(
            ("itens[0].regras.exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("itens[0].regras.exibicao", ModeloFormularioErrorCodes.TextoNaoGravavel));
    }
    [Fact]
    public void Ler_SomenteOperadorInvalido_MantemARecusa()
    {
        DadoColetadoInput item = Montar("CERTIFICADO", 0)
            .ExibidoQuando([[new CondicaoPrecondicaoInput("DADO", "XPTO", JsonSerializer.SerializeToElement("valor"))]]).Construir();

        DaLeitura(Conteudo(item)).Should().Equal(
            ("itens[0].regras.exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"));
    }

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Condicao =>
        [[new CondicaoPrecondicaoInput("DADO", "XPTO", JsonSerializer.SerializeToElement("v\0"))]];

    [Fact]
    public void Ler_ObrigatoriedadeRecusada_ConfereTexto()
    {
        DadoColetadoInput item = Montar("CERTIFICADO", 0).ComObrigatoriedade("QUANDO", Condicao).Construir();
        DaLeitura(Conteudo(item)).Should().Equal(
            ("itens[0].regras.obrigatoriedade.predicado[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("itens[0].regras.obrigatoriedade.predicado", ModeloFormularioErrorCodes.TextoNaoGravavel));
    }

    [Fact]
    public void Ler_OpcoesRecusadas_ConfereValoresECondicao()
    {
        DadoColetadoInput item = Montar("CERTIFICADO", 0, "ESCOLHA_UNICA")
            .ComRestricoes(new RestricaoValorInput("OPCOES_PERMITIDAS", Entradas: [new(["a\0"], Condicao)])).Construir();
        DaLeitura(Conteudo(item)).Should().Equal(
            ("itens[0].regras.restricoes[0].entradas[0].quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("itens[0].regras.restricoes[0].entradas[0].valores", ModeloFormularioErrorCodes.TextoNaoGravavel),
            ("itens[0].regras.restricoes[0].entradas[0].quando", ModeloFormularioErrorCodes.TextoNaoGravavel));
    }

    [Fact]
    public void Ler_ImpedimentoRecusado_ConfereMensagemECondicao()
    {
        DadoColetadoInput item = Montar("CERTIFICADO", 0).ComImpedimento(new ImpedimentoInput(Condicao, "m\0")).Construir();
        DaLeitura(Conteudo(item)).Should().Equal(
            ("itens[0].regras.impedimento.quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("itens[0].regras.impedimento.quando", ModeloFormularioErrorCodes.TextoNaoGravavel),
            ("itens[0].regras.impedimento.mensagem", ModeloFormularioErrorCodes.TextoNaoGravavel),
            ("itens[0].regras.impedimento.mensagem", "ItemFormulario.ImpedimentoMensagemInvalida"));
    }

    [Fact]
    public void Ler_PaginaRecusada_ConfereTexto()
    {
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").Construir() with { Exibicao = Condicao };
        DaLeitura(Conteudo() with { Paginas = [pagina] }).Should().Equal(
            ("paginas[0].exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("paginas[0].exibicao", ModeloFormularioErrorCodes.TextoNaoGravavel));
    }

    [Fact]
    public void Ler_TermoRecusado_ConfereAmbosOsPredicados()
    {
        TermoExigidoInput termo = EntradaDoTermoExigidoDeTeste.Exigindo("LGPD", 0).DaVersao(Guid.NewGuid(), Guid.NewGuid()).Construir() with
        { Regras = new ExibicaoEObrigatoriedadeInput(new ObrigatoriedadeInput("QUANDO", Condicao), Condicao) };
        DaLeitura(Conteudo() with { Termos = [termo] }).Should().Equal(
            ("termos[0].regras.exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("termos[0].regras.obrigatoriedade.predicado[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("termos[0].regras.exibicao", ModeloFormularioErrorCodes.TextoNaoGravavel),
            ("termos[0].regras.obrigatoriedade.predicado", ModeloFormularioErrorCodes.TextoNaoGravavel));
    }

    [Fact]
    public void Ler_GrupoRecusado_ConfereTexto()
    {
        GrupoColetadoInput grupo = EntradaDoGrupoColetadoDeTeste.Compondo("COMPOSICAO", 1).ComRotulo("Grupo").NaSecao("DADOS")
            .ComOcorrencias(1, 10).ComObrigatoriedade("SEMPRE")
            .ComCampos(Montar("DECLARA_IRPF_MEMBRO_FAMILIA", 0).NaSecao(null).Construir()).Construir() with
        { Regras = new ExibicaoEObrigatoriedadeInput(new ObrigatoriedadeInput("SEMPRE"), Condicao) };
        DaLeitura(Conteudo() with { Grupos = [grupo] }).Should().Equal(
            ("grupos[0].regras.exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("grupos[0].regras.exibicao", ModeloFormularioErrorCodes.TextoNaoGravavel));
    }

    [Fact]
    public void Ler_CampoDeGrupoRecusado_ConfereTexto()
    {
        DadoColetadoInput campo = Montar("DECLARA_IRPF_MEMBRO_FAMILIA", 0).NaSecao(null).ExibidoQuando(Condicao).Construir();
        DaLeitura(ComComposicao(campo)).Should().Equal(
            ("grupos[0].subitens[0].regras.exibicao[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("grupos[0].subitens[0].regras.exibicao", ModeloFormularioErrorCodes.TextoNaoGravavel));
    }

    [Theory]
    [InlineData(false, "conjuntoDeDocumentos.documentosExigidos[0]")]
    [InlineData(true, "conjuntoDeDocumentos.gruposDeDocumentos[0].documentos[0]")]
    public void Ler_DocumentoRecusado_ConfereTexto(bool emGrupo, string caminho)
    {
        DocumentoExigidoDoModeloInput documento = new("INSCRICAO", "LAUDO_MEDICO", new IndeferimentoDoDocumentoDoModeloInput(true, "RETIRA_O_ACRESCIMO", []), Condicao);
        ConjuntoDeDocumentosDoModeloInput conjunto = emGrupo ? new([], [new(Documentos: [documento])]) : new([documento], []);
        DaLeitura(Conteudo() with { ConjuntoDeDocumentos = conjunto }).Should().Equal(
            ($"{caminho}.quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ($"{caminho}.quando", ModeloFormularioErrorCodes.TextoNaoGravavel));
    }
    [Fact]
    public void Ler_CondicaoComSubstitutoIsolado_LancaExcecao()
    {
        using JsonDocument documento = JsonDocument.Parse("\"\\uD800\"");
        DadoColetadoInput item = Montar("CERTIFICADO", 0)
            .ExibidoQuando([[new CondicaoPrecondicaoInput("DADO", "IGUAL", documento.RootElement)]]).Construir();

        Action ler = () => DaLeitura(Conteudo(item));
        ler.Should().Throw<InvalidOperationException>();
    }
}
