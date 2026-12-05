namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

internal static class ModalidadeNaAplicacaoDoModeloDeTeste
{
    public static CenarioDaAplicacaoDoModeloDeFormulario Cenario(bool ofertarPessoaComDeficiencia = false)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        ModalidadeSelecionada ampla = Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula);
        ModalidadeSelecionada reservada = Ofertada("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa, Quando("CERTIFICADO", true));
        cenario.Ofertar(ofertarPessoaComDeficiencia ? [ampla, reservada] : [ampla]);
        return cenario;
    }

    public static void CadastrarModalidades(CenarioDaAplicacaoDoModeloDeFormulario cenario) =>
        cenario.Modalidades.ListarVivosAsync(Arg.Any<CancellationToken>()).Returns([
            Modalidade("AC_PCD", "Ampla concorrência, pessoa com deficiência"),
            Modalidade("LB_PCD", "Reserva para pessoa com deficiência"),
        ]);

    private static ModalidadeView Modalidade(string codigo, string nome) =>
        new(Guid.NewGuid(), codigo, nome, null, "ACAO_AFIRMATIVA", "SUPLEMENTAR_AO_TOTAL", null, null, null, null, null,
            PredicadoDnf.SemClausula, null, null);

    public static ModeloFormularioView ModeloNaPosicao(CenarioDaAplicacaoDoModeloDeFormulario cenario, string posicao, string[] valores) => posicao switch
    {
        "item" => Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0), ItemQueCita(Item("QUILOMBOLA", 1), "MODALIDADE", "ALGUM_DE", valores)]),
        "pagina" => ModeloComPagina(valores),
        "termo" => ModeloComTermo(cenario, valores),
        _ => throw new ArgumentOutOfRangeException(nameof(posicao)),
    };

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Condicao(string[] valores) =>
        [[new CondicaoPrecondicaoInput("MODALIDADE", "ALGUM_DE", JsonSerializer.SerializeToElement(valores))]];

    private static ModeloFormularioView ModeloComPagina(string[] valores)
    {
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0)]);
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao("OUTRA", 1).ComTitulo("Outra").Construir() with { Exibicao = Condicao(valores) };
        PaginaDoFormularioInput revisao = modelo.Conteudo.Paginas![1] with { Ordem = 2 };
        return modelo with { Conteudo = modelo.Conteudo with { Paginas = [modelo.Conteudo.Paginas[0], pagina, revisao] } };
    }

    private static ModeloFormularioView ModeloComTermo(CenarioDaAplicacaoDoModeloDeFormulario cenario, string[] valores)
    {
        Guid termo = Guid.NewGuid();
        Guid versao = Guid.NewGuid();
        cenario.Termos.ListarVersoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(
            [new VersaoTermoConsentimentoView(termo, versao, "CONSULTA", 1, new ConteudoDaVersaoDoTermo("Consulta", "Autorizo.", "Base legal", new string('b', 64)))]);
        TermoExigidoInput entrada = EntradaDoTermoExigidoDeTeste.Exigindo("CONSULTA").DaVersao(termo, versao).ExibidoQuando(Condicao(valores)).Construir();
        return Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0)], termos: [entrada]);
    }
}
