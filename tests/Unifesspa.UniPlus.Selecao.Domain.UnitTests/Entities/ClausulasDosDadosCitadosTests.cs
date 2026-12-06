namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ClausulasDosDadosCitadosTests
{
    [Fact]
    public void MesmoDadoEmCondicoesDaRegra_DevolveUmaRecusaComNomeDoCalculado()
    {
        CondicaoRegraDerivacao condicao = CondicaoRegraDerivacao.Criar(0, "AUSENTE", Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!;
        RegraDerivacaoConfigurada regra = RegraDerivacaoConfigurada.Criar(0, null, [condicao, condicao]).Value!;
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar("CALCULO", [regra]).Value!;
        ConfiguracaoDeclarada original = ProcessoConformeFactory.Criar().Declaracao();
        var coleta = new ColetaDeclarada(original.Coleta.Campos, original.Coleta.GruposColetados, original.Coleta.Formularios,
            original.Coleta.TermosExigidos, original.Coleta.OpcoesDeclaradas, [calculo], original.Coleta.ReferenciaTemporalDados);
        var configuracao = new ConfiguracaoDeclarada(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias, coleta, original.DivulgacaoETaxa);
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
        var configuracao = new ConfiguracaoDeclarada(original.Identidade, original.Cronograma, original.Avaliacao, original.Vagas, original.Exigencias, lida.Coleta, original.DivulgacaoETaxa);
        PonteiroNoDocumento.Converter(PendenciasDosDados.RecusasDeDadosCitados(configuracao), lida.Origem)
            .Select(r => (r.Field, r.Error.Code, r.Origem)).Should().Contain(
                ("/coleta/calculosDosDados/1/regras/0/quando/1", DadoColetadoErrorCodes.PrecondicaoCitaDadoNaoColetado, ColetaLidaDeTeste.Renda));
    }
}
