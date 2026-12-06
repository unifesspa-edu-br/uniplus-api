namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Edicao;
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
        return original.ComColeta(coleta);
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
        ConfiguracaoDeclarada configuracao = original.ComColeta(lida.Coleta);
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
        ConfiguracaoDeclarada configuracao = original.ComColeta(lida.Coleta).ComOrigem(lida.Origem);
        lida.Origem.PartesRecusadas.Should().NotBeEmpty();
        PendenciasDosDados.RecusasDeDadosCitados(configuracao).Should().BeEmpty();
    }

    [Fact]
    public void MesmoDadoEmCondicoesDaRegra_DevolveUmaRecusaComNomeDoCalculado()
    {
        CondicaoRegraDerivacao condicao = CondicaoRegraDerivacao.Criar(0, "AUSENTE", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        RegraDerivacaoConfigurada regra = RegraDerivacaoConfigurada.Criar(0, null, [condicao, condicao]).Value!;
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar("CALCULO", [regra]).Value!;
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        var coleta = new ColetaDeclarada(original.Coleta.Campos, original.Coleta.GruposColetados, original.Coleta.Formularios,
            original.Coleta.TermosExigidos, original.Coleta.OpcoesDeclaradas, [calculo], original.Coleta.ReferenciaTemporalDados);
        ConfiguracaoDeclarada configuracao = original.ComColeta(coleta);
        var dados = new DadosDeModalidade([], new Dictionary<string, string>(), new Dictionary<string, string> { ["CALCULO"] = "Nome do cálculo" });
        FieldError recusa = PendenciasDosDados.RecusasDeDadosCitados(configuracao, dados).Should().ContainSingle().Subject;
        recusa.Field.Should().Be("coleta.calculosDosDados[0].regras[0].quando[0]");
        recusa.Origem.Should().Be("AUSENTE");
        recusa.Error.Message.Should().Contain("CALCULO — Nome do cálculo").And.NotContain("AUSENTE");
    }

    [Fact]
    public void CalculoAposRecusado_ClausulaPosterior_ApontaPosicaoEnviada()
    {
        RegraDoCalculoNoDocumento regra = new RegraDoCalculoNoDocumento(0, null, [
            [new(ColetaLidaDeTeste.Escolaridade, "IGUAL", JsonSerializer.SerializeToElement(1))],
            [new(ColetaLidaDeTeste.Renda, "MENOR_IGUAL", JsonSerializer.SerializeToElement(1))]]);
        ColetaLida lida = ColetaLidaDeTeste.LerCalculos(ColetaLidaDeTeste.Calculo(0, "DESCONHECIDO", regra),
            ColetaLidaDeTeste.Calculo(1, ColetaLidaDeTeste.BaixaRenda, regra));
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        ConfiguracaoDeclarada configuracao = original.ComColeta(lida.Coleta);
        PonteiroNoDocumento.Converter(PendenciasDosDados.RecusasDeDadosCitados(configuracao), lida.Origem)
            .Select(r => (r.Field, r.Error.Code, r.Origem)).Should().Contain(
                ("/coleta/calculosDosDados/1/regras/0/quando/1", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado, ColetaLidaDeTeste.Renda));
    }
}
