namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Application.Commands.ListasDeConferencia;
using Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.Cenarios;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ListasVaziasGravadasNoModeloTests
{
    [Fact]
    public void Conferir_ModeloGravado_AceitaSomenteACondicaoGravada()
    {
        CatalogoDoModelo catalogo = Catalogo();
        ConteudoLido gravado = Ler(catalogo, "ALGUM_DE");
        VinculosDoModelo vinculos = ConferenciaDoModelo.VinculosGravados(gravado.ParaConteudo().NaFormaGravada());
        Conferir(Ler(catalogo, "ALGUM_DE", "Outro título"), catalogo, vinculos).Should().BeEmpty();
        Recusa(Conferir(Ler(catalogo, "NENHUM_DE"), catalogo, vinculos));
        Recusa(Conferir(gravado, catalogo, VinculosDoModelo.Nenhum));
    }

    [Fact]
    public void Conferir_OutroDadoComListaVazia_Recusa()
    {
        CatalogoDoModelo catalogo = Catalogo();
        VinculosDoModelo vinculos = ConferenciaDoModelo.VinculosGravados(Ler(catalogo, "ALGUM_DE").ParaConteudo().NaFormaGravada());
        Recusa(Conferir(Ler(catalogo, "ALGUM_DE", dado: "OUTRO"), catalogo, vinculos));
    }

    [Fact]
    public void Conferir_ListaNovaComCondicaoVazia_RecusaNoValor()
    {
        DadoCandidato dado = Opcao();
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> condicoes = [[new("OPCAO", "ALGUM_DE", JsonSerializer.SerializeToElement(Array.Empty<string>()))]];
        List<FieldError> erros = ConferenciaDaLista.Conferir("LISTA", "Lista", null, [new("a", "A", condicoes)], [dado], (true, false));
        erros.Should().Contain(e => e.Field == "itens[0].condicoes[0][0].valor" && e.Error.Message == "O valor informado não é aceito para o dado.");
    }

    private static CatalogoDoModelo Catalogo() => CatalogoDoModelo.De([Opcao(), Opcao("OUTRO")]);

    private static DadoCandidato Opcao(string codigo = "OPCAO")
    {
        DadoCandidato dado = CatalogoDeDadosBuilder.Declarado(codigo, TipoDoDado.Opcao, FonteValoresDado.Catalogo);
        dado.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        return dado;
    }

    private static ConteudoLido Ler(CatalogoDoModelo catalogo, string operador, string titulo = "Título", string dado = "OPCAO")
    {
        IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> condicoes = [[new(dado, operador, JsonSerializer.SerializeToElement(Array.Empty<string>()))]];
        ConteudoDoModeloInput entrada = new([EntradaDaPaginaDoFormularioDeTeste.Secao("DADOS").ComTitulo("Dados").ExibidaQuando(condicoes).Construir()], [], [], [], [], titulo);
        return new LeituraDoConteudo(catalogo.Formatos).Ler(entrada);
    }

    private static List<FieldError> Conferir(ConteudoLido conteudo, CatalogoDoModelo catalogo, VinculosDoModelo vinculos) =>
        ConferenciaDoModelo.Conferir(conteudo, catalogo, new Dictionary<Guid, VersaoTermoConsentimentoView>(), vinculos);

    private static void Recusa(IEnumerable<FieldError> erros) =>
        erros.Should().Contain(e => e.Field == "paginas[0].exibicao[0][0].valor" && e.Error.Message == "Informe ao menos um valor.");
}
