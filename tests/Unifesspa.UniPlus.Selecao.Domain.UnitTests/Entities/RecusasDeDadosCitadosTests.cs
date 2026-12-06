namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RecusasDeDadosCitadosTests
{
    private static ConfiguracaoDerivacaoDado Derivacao(string codigo, params string[] citados) =>
        ConfiguracaoDerivacaoDado.Criar(codigo, [RegraDerivacaoConfigurada.Criar(0, null,
            [.. citados.Select(citado => CondicaoRegraDerivacao.Criar(0, citado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!]).Value!;

    private static ConfiguracaoDeclarada Configuracao(params ConfiguracaoDerivacaoDado[] derivacoes)
    {
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        ColetaDeclarada coleta = new(original.Coleta.Campos, original.Coleta.GruposColetados, original.Coleta.Formularios,
            original.Coleta.TermosExigidos, original.Coleta.OpcoesDeclaradas, derivacoes, original.Coleta.ReferenciaTemporalDados);
        return new(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias, coleta, original.DivulgacaoETaxa);
    }

    [Fact]
    public void DadosAusentes_EmDerivacoesDiferentes_DevolveTodasAsRecusas()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Derivacao("CALCULO_Z", "AUSENTE_Z"), Derivacao("CALCULO_A", "AUSENTE_A"));
        PendenciasDosDados.RecusasDeDadosCitados(configuracao).Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
            ("coleta.calculosDosDados[0].regras[0].quando[0]", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado, "AUSENTE_Z"),
            ("coleta.calculosDosDados[1].regras[0].quando[0]", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado, "AUSENTE_A"));
    }

    [Fact]
    public void DadosAusentes_NaMesmaRegra_DevolveUmaRecusaPorDado()
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Derivacao("CALCULO", "AUSENTE_Z", "AUSENTE_A"));
        PendenciasDosDados.RecusasDeDadosCitados(configuracao).Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
            ("coleta.calculosDosDados[0].regras[0].quando[0]", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado, "AUSENTE_Z"),
            ("coleta.calculosDosDados[0].regras[0].quando[0]", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado, "AUSENTE_A"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Painel_RefleteListaDeRecusas(bool ausente)
    {
        ConfiguracaoDeclarada configuracao = Configuracao(Derivacao("CALCULO", ausente ? "AUSENTE" : "CALCULO"));
        bool vazio = PendenciasDosDados.RecusasDeDadosCitados(configuracao).Count == 0;
        ChecklistDeConformidade.AvaliarConformidade(configuracao, CadastrosDeTeste.Para(ProcessoConformeFactory.Criar()))
            .Single(item => item.Codigo == "derivacao_dados_citados_inexistentes").Ok.Should().Be(vazio);
    }

    [Fact]
    public void CalculosForaDaOrdemCanonica_PonteiroApontaPosicaoEnviada()
    {
        ColetaLida lida = ColetaLidaDeTeste.LerCalculos(
            ColetaLidaDeTeste.Calculo(0, "DESCONHECIDO", ColetaLidaDeTeste.Quando(0, ColetaLidaDeTeste.Renda, 1)),
            ColetaLidaDeTeste.Calculo(1, ColetaLidaDeTeste.Escolaridade, ColetaLidaDeTeste.Quando(0, ColetaLidaDeTeste.Renda, 1)),
            ColetaLidaDeTeste.Calculo(2, ColetaLidaDeTeste.BaixaRenda, ColetaLidaDeTeste.Quando(0, ColetaLidaDeTeste.Escolaridade, 1)));
        ConfiguracaoDeclarada original = Configuracao();
        ConfiguracaoDeclarada configuracao = new(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas,
            original.Exigencias, lida.Coleta, original.DivulgacaoETaxa);
        PonteiroNoDocumento.Converter(PendenciasDosDados.RecusasDeDadosCitados(configuracao), lida.Origem)
            .Select(c => (c.Field, c.Error.Code, c.Origem)).Should().Equal(
                ("/coleta/calculosDosDados/1/regras/0/quando/0", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado, ColetaLidaDeTeste.Renda));
    }
    [Fact]
    public void CalculoRecusadoNaLeitura_NaoGeraRecusaPelaMesmaAusencia()
    {
        ColetaLida lida = ColetaLidaDeTeste.LerCalculos(
            ColetaLidaDeTeste.Calculo(0, ColetaLidaDeTeste.Escolaridade),
            ColetaLidaDeTeste.Calculo(1, ColetaLidaDeTeste.BaixaRenda, ColetaLidaDeTeste.Quando(0, ColetaLidaDeTeste.Escolaridade, 1)));
        ConfiguracaoDeclarada original = Configuracao();
        ConfiguracaoDeclarada configuracao = new(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas,
            original.Exigencias, lida.Coleta, original.DivulgacaoETaxa)
        { Origem = lida.Origem };
        lida.Origem.PartesRecusadas.Should().NotBeEmpty();
        PendenciasDosDados.RecusasDeDadosCitados(configuracao).Should().BeEmpty();
    }

}
