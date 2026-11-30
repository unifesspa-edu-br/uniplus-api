namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Mappings;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Mappings;
using Unifesspa.UniPlus.Configuracao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Configuracao.Domain.Interfaces;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O operador de cada condição lida sai com código e rótulo, e o rótulo segue a quantidade de valores do dado citado:
/// um valor compara, vários valores querem dizer que o conjunto inclui o valor.
/// </summary>
public sealed class OperadorDasCondicoesNaLeituraTests
{
    [Theory(DisplayName = "O operador da condição do predicado sai com o código e o rótulo do catálogo no sentido do dado")]
    [InlineData(Operador.Igual, QuantidadeDeValores.ValorUnico)]
    [InlineData(Operador.Diferente, QuantidadeDeValores.ValorUnico)]
    [InlineData(Operador.AlgumDe, QuantidadeDeValores.ValorUnico)]
    [InlineData(Operador.NenhumDe, QuantidadeDeValores.ValorUnico)]
    [InlineData(Operador.Igual, QuantidadeDeValores.VariosValores)]
    [InlineData(Operador.Diferente, QuantidadeDeValores.VariosValores)]
    [InlineData(Operador.AlgumDe, QuantidadeDeValores.VariosValores)]
    [InlineData(Operador.NenhumDe, QuantidadeDeValores.VariosValores)]
    public void ToDto_Predicado_OperadorComRotuloConformeAQuantidade(Operador operador, QuantidadeDeValores quantidade)
    {
        PredicadoDnf predicado = Predicado("DADO_CITADO", operador);

        CondicaoDoPredicadoDto condicao = PredicadoDnfMapping.ToDto(predicado, QuantidadesDeTeste.De(("DADO_CITADO", quantidade))).Single().Single();

        condicao.Operador.Codigo.Should().Be(operador.Codigo());
        condicao.Operador.Rotulo.Should().Be(RotuloEsperado(operador, quantidade));
    }

    [Fact(DisplayName = "O igual a sobre dado de vários valores tem rótulo diferente do igual a sobre dado de um valor")]
    public void ToDto_IgualEmDadoDeUmValorEDeVariosValores_TemRotulosDiferentes()
    {
        PredicadoDnf predicado = Predicado("DADO_CITADO", Operador.Igual);

        string umValor = PredicadoDnfMapping.ToDto(predicado, QuantidadesDeTeste.De(("DADO_CITADO", QuantidadeDeValores.ValorUnico))).Single().Single().Operador.Rotulo;
        string variosValores = PredicadoDnfMapping.ToDto(predicado, QuantidadesDeTeste.De(("DADO_CITADO", QuantidadeDeValores.VariosValores))).Single().Single().Operador.Rotulo;

        umValor.Should().Be(Operador.Igual.Rotulo());
        variosValores.Should().NotBe(umValor);
    }

    [Fact(DisplayName = "Cada condição do conteúdo do modelo leva o rótulo conforme a quantidade do dado que ela cita")]
    public void ToDto_ConteudoComDadosDeUmEDeVariosValores_CadaCondicaoComOSeuRotulo()
    {
        ConteudoDoModelo conteudo = ConteudoComExibicaoSobre("DADO_DE_UM_VALOR", "DADO_DE_VARIOS_VALORES");
        QuantidadesDosDadosCitados quantidades = QuantidadesDeTeste.De(
            ("DADO_DE_UM_VALOR", QuantidadeDeValores.ValorUnico), ("DADO_DE_VARIOS_VALORES", QuantidadeDeValores.VariosValores));

        ConteudoDoModeloDto leitura = conteudo.ToDto(quantidades);

        IReadOnlyList<CondicaoPrecondicaoDto> condicoes = [.. leitura.Itens.Single().Regras.Exibicao!.Single()];
        condicoes.Select(static c => c.Operador.Rotulo).Should().Equal(
            RotuloEsperado(Operador.Igual, QuantidadeDeValores.ValorUnico), RotuloEsperado(Operador.Igual, QuantidadeDeValores.VariosValores));
        condicoes.Should().OnlyContain(static c => c.Operador.Codigo == "IGUAL");
    }

    [Fact(DisplayName = "Os dados citados nas condições do modelo saem na lista que o catálogo lê")]
    public void DadosCitadosNasCondicoes_ConteudoComDuasCondicoes_ListaOsDoisDados()
    {
        ConteudoDoModelo conteudo = ConteudoComExibicaoSobre("DADO_A", "DADO_B");

        conteudo.DadosCitadosNasCondicoes().Should().BeEquivalentTo(["DADO_A", "DADO_B"]);
    }

    [Fact(DisplayName = "A quantidade é lida do catálogo só para os dados citados, uma vez cada")]
    public async Task LerAsync_DadosCitadosRepetidos_LeOCatalogoUmaVezPorDado()
    {
        IDadoCandidatoRepository catalogo = Substitute.For<IDadoCandidatoRepository>();
        catalogo.ListarQuantidadesPorCodigoAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<string, QuantidadeDeValores> { ["DADO_A"] = QuantidadeDeValores.VariosValores });

        QuantidadesDosDadosCitados quantidades = await QuantidadesDoCatalogo.LerAsync(catalogo, ["DADO_A", "DADO_A"], CancellationToken.None);

        await catalogo.Received(1).ListarQuantidadesPorCodigoAsync(
            Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.SequenceEqual(new[] { "DADO_A" })), Arg.Any<CancellationToken>());
        quantidades.Operador("DADO_A", Operador.Igual).Rotulo.Should().Be(RotuloEsperado(Operador.Igual, QuantidadeDeValores.VariosValores));
    }

    [Fact(DisplayName = "Sem dado citado, o catálogo não é lido")]
    public async Task LerAsync_SemDadoCitado_NaoLeOCatalogo()
    {
        IDadoCandidatoRepository catalogo = Substitute.For<IDadoCandidatoRepository>();

        await QuantidadesDoCatalogo.LerAsync(catalogo, [], CancellationToken.None);

        await catalogo.DidNotReceiveWithAnyArgs().ListarQuantidadesPorCodigoAsync(default!, default);
    }

    private static string RotuloEsperado(Operador operador, QuantidadeDeValores quantidade) =>
        quantidade == QuantidadeDeValores.ValorUnico ? operador.Rotulo() : OperadoresDoDado.Rotulo(operador, quantidade);

    private static PredicadoDnf Predicado(string dado, Operador operador) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, Condicao(dado, operador))]).Value!;

    private static CondicaoDnf Condicao(string dado, Operador operador) =>
        CondicaoDnf.Criar(dado, operador, ValorDe(operador)).Value!;

    private static JsonElement ValorDe(Operador operador) =>
        operador is Operador.AlgumDe or Operador.NenhumDe
            ? JsonSerializer.SerializeToElement(new[] { "OPCAO_A" })
            : JsonSerializer.SerializeToElement("OPCAO_A");

    private static ConteudoDoModelo ConteudoComExibicaoSobre(string primeiroDado, string segundoDado)
    {
        PredicadoDnf exibicao = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(0, Condicao(primeiroDado, Operador.Igual)), (0, Condicao(segundoDado, Operador.Igual))]).Value!;
        ItemDoModelo item = new(
            "RENDA", 0, null, new ApresentacaoDoCampo("Renda familiar", TipoDeCampo.Numero), null,
            new RegrasDoCampo(exibicao, Obrigatoriedade.Sempre, []));
        return new ConteudoDoModelo(null, [], [item], [], [], []);
    }
}
