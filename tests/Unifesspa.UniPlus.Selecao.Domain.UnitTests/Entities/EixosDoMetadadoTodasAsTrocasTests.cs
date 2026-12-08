namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class EixosDoMetadadoTodasAsTrocasTests
{
    [Fact]
    public void EixosCongeladosTrocados_DadoCitadoComDoisEixos_DevolveAmbos()
    {
        EixosDoMetadadoCongelado publicado = new(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, "INSCRICAO");
        DadosDasVersoesPublicadas publicadas = DadosDasVersoesPublicadas.De(
            [VersoesPublicadasDeTeste.Versao([], [DadoColetadoDeTeste.Coletando("DADO", 0).Construir()])],
            [new EixosDeVersaoPublicada(new Dictionary<string, EixosDoMetadadoCongelado> { ["DADO"] = publicado }, new Dictionary<string, string>())]);
        EixosDoMetadadoCongelado novo = new(TipoDoDado.SimOuNao, QuantidadeDeValores.VariosValores, "INSCRICAO");

        publicadas.EixosCongeladosTrocados(new Dictionary<string, EixosDoMetadadoCongelado> { ["DADO"] = novo }, new Dictionary<string, string>())
            .Should().Equal(new TrocaDeEixo("DADO", "domínio", "OPCAO"), new TrocaDeEixo("DADO", "cardinalidade", "VALOR_UNICO"));
    }
    [Fact]
    public void EixosCongeladosTrocados_OperacoesPublicadasDiferentes_DevolveCadaValor()
    {
        DadosDasVersoesPublicadas publicadas = DadosDasVersoesPublicadas.De(
            [VersoesPublicadasDeTeste.Versao([], []), VersoesPublicadasDeTeste.Versao([], [])], [
            new(new Dictionary<string, EixosDoMetadadoCongelado>(), new Dictionary<string, string> { ["RESUMO"] = "EXISTE" }),
            new(new Dictionary<string, EixosDoMetadadoCongelado>(), new Dictionary<string, string> { ["RESUMO"] = "SOMA" })]);

        publicadas.EixosCongeladosTrocados(new Dictionary<string, EixosDoMetadadoCongelado>(), new Dictionary<string, string> { ["RESUMO"] = "CONTAGEM" })
            .Should().Equal(new TrocaDeEixo("RESUMO", "operação do agregado", "EXISTE", true),
                new TrocaDeEixo("RESUMO", "operação do agregado", "SOMA", true));
    }
}
