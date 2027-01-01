namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AlteracaoDaDistribuicaoComModalidadeCitadaTests
{
    [Fact]
    public async Task AlterarDistribuicao_ItemCitaModalidadeRetirada_Recusa() => await ConferirAsync("item");

    [Fact]
    public async Task AlterarDistribuicao_PaginaCitaModalidadeRetirada_Recusa() => await ConferirAsync("pagina");

    [Fact]
    public async Task AlterarDistribuicao_TermoCitaModalidadeRetirada_Recusa() => await ConferirAsync("termo");

    [Fact]
    public async Task AlterarDistribuicao_DocumentoCitaModalidadeRetirada_Recusa() => await ConferirAsync("documento");

    private static async Task ConferirAsync(string posicao)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.DeclararAtendimentoEspecializado();
        cenario.Ofertar(Ampla(), Ofertada("AC_PCD", NaturezaLegalModalidade.AcaoAfirmativa, Quando("CERTIFICADO", true)));
        ModeloFormularioView modelo = ModeloNaPosicao(cenario, posicao);
        Result<AplicacaoDeModeloDto> aplicado = await cenario.AplicarAsync(modelo);
        aplicado.IsSuccess.Should().BeTrue(string.Join("; ", aplicado.Errors.Select(static erro => erro.Error.Message)));
        ConfiguracaoDeclarada estadoAnterior = cenario.Processo.Declaracao();
        Result resultado = cenario.AlterarOferta(Ampla());
        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("ProcessoSeletivo.ModalidadeReferenciadaPorExigenciaViva");
        resultado.Error.Message.Should().Be("Uma condição cita a modalidade 'AC_PCD — Ampla concorrência, ação afirmativa da Unifesspa para pessoas com deficiência', que deixaria de ser ofertada. Procure a condição nos documentos exigidos, nos itens, grupos ou páginas do formulário, nas regras de derivação, nos critérios de desempate, nos termos exigidos, nas conferências das bancas, nas condições do público das etapas ou na homologação das inscrições e ajuste-a ou remova-a antes de redefinir a distribuição de vagas.");
        cenario.Processo.Declaracao().Should().BeEquivalentTo(estadoAnterior);
    }

    private static Unifesspa.UniPlus.Selecao.Domain.Entities.ModalidadeSelecionada Ampla() =>
        Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula);

    private static IReadOnlyList<IReadOnlyList<CondicaoPrecondicaoInput>> Condicao() =>
        [[new CondicaoPrecondicaoInput("MODALIDADE", "ALGUM_DE", JsonSerializer.SerializeToElement(new[] { "AC_PCD" }))]];

    private static ModeloFormularioView ModeloNaPosicao(CenarioDaAplicacaoDoModeloDeFormulario cenario, string posicao) => posicao switch
    {
        "item" => Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0), ItemQueCita(Item("QUILOMBOLA", 1), "MODALIDADE", "ALGUM_DE", new[] { "AC_PCD" })]),
        "pagina" => ModeloComPagina(),
        "termo" => ModeloComTermo(cenario),
        _ => ModeloComDocumentos(DocumentoDoModelo("LAUDO_MEDICO", "PCD") with { Quando = Condicao() }),
    };

    private static ModeloFormularioView ModeloComPagina()
    {
        ModeloFormularioView modelo = Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0)]);
        PaginaDoFormularioInput pagina = EntradaDaPaginaDoFormularioDeTeste.Secao("OUTRA", 1).ComTitulo("Outra").Construir() with { Exibicao = Condicao() };
        PaginaDoFormularioInput revisao = modelo.Conteudo.Paginas![1] with { Ordem = 2 };
        return modelo with { Conteudo = modelo.Conteudo with { Paginas = [modelo.Conteudo.Paginas[0], pagina, revisao] } };
    }

    private static ModeloFormularioView ModeloComTermo(CenarioDaAplicacaoDoModeloDeFormulario cenario)
    {
        Guid termo = Guid.NewGuid();
        Guid versao = Guid.NewGuid();
        cenario.Termos.ListarVersoesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(
            [new VersaoTermoConsentimentoView(termo, versao, "CONSULTA", 1, new ConteudoDaVersaoDoTermo("Consulta", "Autorizo.", "Base legal", new string('b', 64)))]);
        TermoExigidoInput entrada = EntradaDoTermoExigidoDeTeste.Exigindo("CONSULTA").DaVersao(termo, versao).ExibidoQuando(Condicao()).Construir();
        return Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0)], termos: [entrada]);
    }
}
