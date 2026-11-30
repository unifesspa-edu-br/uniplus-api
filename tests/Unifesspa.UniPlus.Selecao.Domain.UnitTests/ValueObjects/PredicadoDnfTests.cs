namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Cobre CA-01, CA-03 e CA-11 (ADR-0111) e a avaliação ternária.</summary>
public sealed class PredicadoDnfTests
{
    private static CondicaoDnf Booleana(string dado, bool valor) =>
        CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!;

    [Fact(DisplayName = "PredicadoDnf_SemClausulas_Avalia_Falso")]
    public void PredicadoDnf_SemClausulas_Avalia_Falso()
    {
        Result<PredicadoDnf> resultado = PredicadoDnf.CriarDeCondicoesAgrupadas([]);

        resultado.IsSuccess.Should().BeTrue("zero cláusulas é um estado estruturalmente válido");
        resultado.Value!.Clausulas.Should().BeEmpty();
        resultado.Value.Avaliar(new Dictionary<string, DadoResolvido>()).Should().Be(
            Ternario.Falso, "zero cláusulas é estado estrutural — nunca casa com ninguém, não se confunde com indeterminação");
    }

    [Fact(DisplayName = "PredicadoDnf_CriarDeCondicoesAgrupadas_Ignora_Ordinais_Ausentes")]
    public void PredicadoDnf_CriarDeCondicoesAgrupadas_Ignora_Ordinais_Ausentes()
    {
        Result<PredicadoDnf> resultado = PredicadoDnf.CriarDeCondicoesAgrupadas(
        [
            (1, Booleana("PCD", true)),
            (3, Booleana("QUILOMBOLA", true)),
            (5, Booleana("EGRESSO_ESCOLA_PUBLICA", true)),
        ]);

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value!.Clausulas.Should().HaveCount(3, "os ordinais 2 e 4 ausentes não geram cláusulas vazias");
    }

    [Fact(DisplayName = "PredicadoDnf_Avaliar_Combina_Clausulas_Ou_E_Condicoes_E")]
    public void PredicadoDnf_Avaliar_Combina_Clausulas_Ou_E_Condicoes_E()
    {
        // (PCD=true E QUILOMBOLA=true) OU (EGRESSO_ESCOLA_PUBLICA=true)
        Result<PredicadoDnf> resultado = PredicadoDnf.CriarDeCondicoesAgrupadas(
        [
            (1, Booleana("PCD", true)),
            (1, Booleana("QUILOMBOLA", true)),
            (2, Booleana("EGRESSO_ESCOLA_PUBLICA", true)),
        ]);
        PredicadoDnf predicado = resultado.Value!;

        Dictionary<string, DadoResolvido> soPcd = new()
        {
            ["PCD"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(true)),
            ["QUILOMBOLA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false)),
            ["EGRESSO_ESCOLA_PUBLICA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false)),
        };
        predicado.Avaliar(soPcd).Should().Be(Ternario.Falso, "a primeira cláusula exige AMBAS as condições");

        Dictionary<string, DadoResolvido> soEgresso = new()
        {
            ["PCD"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false)),
            ["QUILOMBOLA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false)),
            ["EGRESSO_ESCOLA_PUBLICA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(true)),
        };
        predicado.Avaliar(soEgresso).Should().Be(Ternario.Verdadeiro, "a segunda cláusula sozinha já satisfaz o OU");
    }

    [Fact(DisplayName = "Dado não resolvível é Indeterminado (fail-closed) — nunca Falso, nunca lança")]
    public void PredicadoDnf_Avaliar_Dado_Nao_Resolvivel_E_Indeterminado()
    {
        Result<PredicadoDnf> resultado = PredicadoDnf.CriarDeCondicoesAgrupadas([(1, Booleana("SEXO_DESCONHECIDO", true))]);
        PredicadoDnf predicado = resultado.Value!;

        Action avaliar = () => predicado.Avaliar(new Dictionary<string, DadoResolvido>());

        avaliar.Should().NotThrow();
        predicado.Avaliar(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Indeterminado);
    }

    // ── Extensão dinâmica/multivalorada ──

    private static CondicaoDnf Categorica(string dado, Operador operador, JsonElement valor) =>
        CondicaoDnf.Criar(dado, operador, valor).Value!;

    private static JsonElement ArrayJson(params string[] valores) =>
        JsonSerializer.SerializeToElement(valores);

    private static JsonElement StringJson(string valor) =>
        JsonSerializer.SerializeToElement(valor);

    [Fact(DisplayName = "IGUAL em dado multivalorado é pertinência no conjunto do candidato")]
    public void Avaliar_IgualEmDadoMultivalorado_Pertinencia()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(1, Categorica("MODALIDADE", Operador.Igual, StringJson("LB_PPI")))]).Value!;

        Dictionary<string, DadoResolvido> dados = new()
        {
            ["MODALIDADE"] = DadoResolvido.Resolvido(ArrayJson("LB_PPI", "AC")),
        };

        predicado.Avaliar(dados).Should().Be(Ternario.Verdadeiro, "LB_PPI pertence ao conjunto [LB_PPI, AC] do candidato");
    }

    [Fact(DisplayName = "IGUAL em dado multivalorado sem o valor no conjunto é falso (contraprova)")]
    public void Avaliar_IgualEmDadoMultivalorado_ForaDoConjunto_Falso()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(1, Categorica("MODALIDADE", Operador.Igual, StringJson("LB_Q")))]).Value!;

        Dictionary<string, DadoResolvido> dados = new()
        {
            ["MODALIDADE"] = DadoResolvido.Resolvido(ArrayJson("LB_PPI", "AC")),
        };

        predicado.Avaliar(dados).Should().Be(Ternario.Falso);
    }

    [Fact(DisplayName = "ALGUM_DE em dado multivalorado é interseção — vazia resolve falso")]
    public void Avaliar_EmDadoMultivalorado_IntersecaoVazia_Falso()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(1, Categorica("MODALIDADE", Operador.AlgumDe, ArrayJson("LB_PPI", "LB_Q")))]).Value!;

        Dictionary<string, DadoResolvido> dados = new()
        {
            ["MODALIDADE"] = DadoResolvido.Resolvido(ArrayJson("AC")),
        };

        predicado.Avaliar(dados).Should().Be(Ternario.Falso, "[AC] intersecta [LB_PPI, LB_Q] em vazio");
    }

    [Fact(DisplayName = "ALGUM_DE em dado multivalorado é interseção — não vazia resolve verdadeiro")]
    public void Avaliar_EmDadoMultivalorado_IntersecaoNaoVazia_Verdadeiro()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(1, Categorica("MODALIDADE", Operador.AlgumDe, ArrayJson("LB_PPI", "LB_Q")))]).Value!;

        Dictionary<string, DadoResolvido> dados = new()
        {
            ["MODALIDADE"] = DadoResolvido.Resolvido(ArrayJson("AC", "LB_PPI")),
        };

        predicado.Avaliar(dados).Should().Be(Ternario.Verdadeiro, "[AC, LB_PPI] intersecta [LB_PPI, LB_Q] em [LB_PPI], não vazio");
    }

    [Fact(DisplayName = "Avaliação escalar não regride com a extensão multivalorada")]
    public void Avaliar_DadoEscalar_ComportamentoPreservado()
    {
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(1, Categorica("SEXO", Operador.Igual, StringJson("MASCULINO")))]).Value!;

        Dictionary<string, DadoResolvido> dados = new() { ["SEXO"] = DadoResolvido.Resolvido(StringJson("MASCULINO")) };

        predicado.Avaliar(dados).Should().Be(Ternario.Verdadeiro, "dado escalar (não-array) segue o ramo original, sem mudança de comportamento");
    }

    // ── Operadores de exclusão (DIFERENTE/NENHUM_DE) e tabela-verdade ternária ──

    private static PredicadoDnf Predicado(params (int Clausula, CondicaoDnf Condicao)[] linhas) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas(linhas).Value!;

    private static Dictionary<string, DadoResolvido> Dados(string chave, JsonElement valor) =>
        new(StringComparer.Ordinal) { [chave] = DadoResolvido.Resolvido(valor) };

    [Theory(DisplayName = "DIFERENTE escalar: nega IGUAL quando o dado está resolvido")]
    [InlineData("FEMININO", Ternario.Verdadeiro)]
    [InlineData("MASCULINO", Ternario.Falso)]
    public void Diferente_Escalar_NegaIgualQuandoResolvido(string valorCandidato, Ternario esperado)
    {
        PredicadoDnf predicado = Predicado((1, Categorica("SEXO", Operador.Diferente, StringJson("MASCULINO"))));

        predicado.Avaliar(Dados("SEXO", StringJson(valorCandidato))).Should().Be(esperado);
    }

    [Fact(DisplayName = "DIFERENTE nunca inverte ausência para Verdadeiro — dado ausente é Indeterminado")]
    public void Diferente_DadoAusente_Indeterminado()
    {
        PredicadoDnf predicado = Predicado((1, Categorica("SEXO", Operador.Diferente, StringJson("MASCULINO"))));

        predicado.Avaliar(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Indeterminado);
    }

    [Theory(DisplayName = "NENHUM_DE categórico: nega ALGUM_DE quando o dado está resolvido")]
    [InlineData("PARDA", Ternario.Verdadeiro)]
    [InlineData("PRETA", Ternario.Falso)]
    public void NaoEm_Categorico_NegaEmQuandoResolvido(string valorCandidato, Ternario esperado)
    {
        PredicadoDnf predicado = Predicado(
            (1, Categorica("COR_RACA", Operador.NenhumDe, ArrayJson("PRETA"))));

        predicado.Avaliar(Dados("COR_RACA", StringJson(valorCandidato))).Should().Be(esperado);
    }

    [Fact(DisplayName = "NENHUM_DE nunca inverte ausência para Verdadeiro — dado ausente é Indeterminado")]
    public void NaoEm_DadoAusente_Indeterminado()
    {
        PredicadoDnf predicado = Predicado((1, Categorica("COR_RACA", Operador.NenhumDe, ArrayJson("PRETA"))));

        predicado.Avaliar(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Indeterminado);
    }

    [Fact(DisplayName = "ALGUM_DE [] com dado resolvido é Falso (interseção vazia)")]
    public void Em_ListaVazia_ComDadoResolvido_Falso()
    {
        PredicadoDnf predicado = Predicado((1, Categorica("COR_RACA", Operador.AlgumDe, ArrayJson())));

        predicado.Avaliar(Dados("COR_RACA", StringJson("PARDA"))).Should().Be(Ternario.Falso);
    }

    [Fact(DisplayName = "NENHUM_DE [] com dado resolvido é Verdadeiro (não pertence ao vazio)")]
    public void NaoEm_ListaVazia_ComDadoResolvido_Verdadeiro()
    {
        PredicadoDnf predicado = Predicado((1, Categorica("COR_RACA", Operador.NenhumDe, ArrayJson())));

        predicado.Avaliar(Dados("COR_RACA", StringJson("PARDA"))).Should().Be(Ternario.Verdadeiro);
    }

    [Fact(DisplayName = "ALGUM_DE []/NENHUM_DE [] com dado ausente continuam Indeterminado — a ausência tem precedência sobre a semântica de lista vazia")]
    public void EmOuNaoEmListaVazia_ComDadoAusente_Indeterminado()
    {
        PredicadoDnf emVazio = Predicado((1, Categorica("COR_RACA", Operador.AlgumDe, ArrayJson())));
        PredicadoDnf naoEmVazio = Predicado((1, Categorica("COR_RACA", Operador.NenhumDe, ArrayJson())));

        emVazio.Avaliar(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Indeterminado);
        naoEmVazio.Avaliar(new Dictionary<string, DadoResolvido>()).Should().Be(Ternario.Indeterminado);
    }

    [Fact(DisplayName = "Dado presente com estado Indeterminado é Indeterminado, não Falso")]
    public void Avaliar_DadoIndeterminado_Indeterminado()
    {
        PredicadoDnf predicado = Predicado((1, Booleana("PCD", true)));

        Dictionary<string, DadoResolvido> dados = new(StringComparer.Ordinal) { ["PCD"] = DadoResolvido.Indeterminado() };

        predicado.Avaliar(dados).Should().Be(Ternario.Indeterminado);
    }

    [Fact(DisplayName = "Um dado sem valor não pode ser construído como resolvido — o estado é declarado, nunca inferido do nulo")]
    public void DadoResolvido_ResolvidoComNulo_Recusado()
    {
        using JsonDocument nulo = JsonDocument.Parse("null");

        Action comNulo = () => DadoResolvido.Resolvido(nulo.RootElement.Clone());
        Action comIndefinido = () => DadoResolvido.Resolvido(default);

        comNulo.Should().Throw<ArgumentException>(
            "aceitar null como resolvido reintroduziria a ambiguidade entre não-aplicável e indeterminado");
        comIndefinido.Should().Throw<ArgumentException>();
    }

    [Fact(DisplayName = "Comparação numérica sobre valor de tipo incoerente é Indeterminado, nunca lança")]
    public void Avaliar_ComparacaoNumericaComValorIncoerente_IndeterminadoSemLancar()
    {
        PredicadoDnf predicado = Predicado(
            (1, Categorica("FAIXA_ETARIA", Operador.MaiorIgual, JsonSerializer.SerializeToElement(18))));

        Action avaliar = () => predicado.Avaliar(Dados("FAIXA_ETARIA", StringJson("NAO_NUMERICO")));

        avaliar.Should().NotThrow();
        predicado.Avaliar(Dados("FAIXA_ETARIA", StringJson("NAO_NUMERICO"))).Should().Be(Ternario.Indeterminado);
    }

    [Fact(DisplayName = "IGUAL escalar com tipo de dado incoerente com o valor configurado é Indeterminado, não Falso")]
    public void Avaliar_IgualComTipoIncoerente_Indeterminado()
    {
        PredicadoDnf predicado = Predicado((1, Booleana("PCD", true)));

        predicado.Avaliar(Dados("PCD", StringJson("SIM"))).Should().Be(Ternario.Indeterminado);
    }

    [Fact(DisplayName = "Propagação E: Falso vence sobre Indeterminado na mesma cláusula")]
    public void ClausulaAvaliar_FalsoVenceSobreIndeterminado()
    {
        PredicadoDnf predicado = Predicado(
            (1, Booleana("PCD", true)),
            (1, Booleana("DADO_AUSENTE", true)));

        // PCD=false (Falso) E DADO_AUSENTE (Indeterminado) -> Falso vence.
        predicado.Avaliar(Dados("PCD", JsonSerializer.SerializeToElement(false))).Should().Be(Ternario.Falso);
    }

    [Fact(DisplayName = "Propagação E: Indeterminado vence quando nenhuma condição é Falso")]
    public void ClausulaAvaliar_IndeterminadoVenceSemFalso()
    {
        PredicadoDnf predicado = Predicado(
            (1, Booleana("PCD", true)),
            (1, Booleana("DADO_AUSENTE", true)));

        Dictionary<string, DadoResolvido> dados = new() { ["PCD"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(true)) };

        // PCD=true (Verdadeiro) E DADO_AUSENTE (Indeterminado) -> Indeterminado.
        predicado.Avaliar(dados).Should().Be(Ternario.Indeterminado);
    }

    [Fact(DisplayName = "Propagação OU: Verdadeiro vence sobre qualquer outra cláusula")]
    public void PredicadoAvaliar_VerdadeiroVenceSobreIndeterminadoEFalso()
    {
        PredicadoDnf predicado = Predicado(
            (1, Booleana("EGRESSO_ESCOLA_PUBLICA", true)),
            (2, Booleana("DADO_AUSENTE", true)),
            (3, Booleana("QUILOMBOLA", true)));

        Dictionary<string, DadoResolvido> dados = new()
        {
            ["EGRESSO_ESCOLA_PUBLICA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(true)),
            ["QUILOMBOLA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false)),
        };

        predicado.Avaliar(dados).Should().Be(Ternario.Verdadeiro);
    }

    [Fact(DisplayName = "Propagação OU: Indeterminado vence sobre Falso quando nenhuma cláusula é Verdadeira")]
    public void PredicadoAvaliar_IndeterminadoVenceSobreFalsoSemVerdadeiro()
    {
        PredicadoDnf predicado = Predicado(
            (1, Booleana("QUILOMBOLA", true)),
            (2, Booleana("DADO_AUSENTE", true)));

        Dictionary<string, DadoResolvido> dados = new() { ["QUILOMBOLA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false)) };

        predicado.Avaliar(dados).Should().Be(Ternario.Indeterminado);
    }

    [Fact(DisplayName = "Propagação OU: Falso só quando TODAS as cláusulas são Falso (nenhuma indeterminada, nenhuma verdadeira)")]
    public void PredicadoAvaliar_FalsoQuandoTodasAsClausulasSaoFalso()
    {
        PredicadoDnf predicado = Predicado(
            (1, Booleana("QUILOMBOLA", true)),
            (2, Booleana("PCD", true)));

        Dictionary<string, DadoResolvido> dados = new()
        {
            ["QUILOMBOLA"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false)),
            ["PCD"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(false)),
        };

        predicado.Avaliar(dados).Should().Be(Ternario.Falso);
    }

    // ── NAO_APLICAVEL é estado próprio do átomo, distinto de INDETERMINADO ──

    private static Dictionary<string, DadoResolvido> Estados(params (string Dado, DadoResolvido Estado)[] entradas) =>
        entradas.ToDictionary(static e => e.Dado, static e => e.Estado, StringComparer.Ordinal);

    [Theory(DisplayName = "Átomo sobre dado NAO_APLICAVEL é não-aplicável para todo operador — a negação não inverte a inaplicabilidade")]
    [InlineData(Operador.Igual)]
    [InlineData(Operador.Diferente)]
    [InlineData(Operador.AlgumDe)]
    [InlineData(Operador.NenhumDe)]
    [InlineData(Operador.MaiorIgual)]
    [InlineData(Operador.MenorIgual)]
    public void Atomo_SobreDadoNaoAplicavel_NuncaEhVerdadeiro(Operador operador)
    {
        JsonElement valor = operador switch
        {
            Operador.AlgumDe or Operador.NenhumDe => ArrayJson("SIM"),
            Operador.MaiorIgual or Operador.MenorIgual => JsonSerializer.SerializeToElement(18),
            _ => StringJson("SIM"),
        };
        PredicadoDnf predicado = Predicado((1, Categorica("CONCORRER_PCD", operador, valor)));

        Ternario resultado = predicado.Avaliar(Estados(("CONCORRER_PCD", DadoResolvido.NaoAplicavel())));

        resultado.Should().Be(
            Ternario.Falso,
            "o candidato não é PcD, então o opt-in não se aplica — nem satisfaz o gatilho, nem fica pendente esperando resposta");
    }

    [Fact(DisplayName = "Um dado resolvido sobrevive ao descarte do documento que o originou")]
    public void DadoResolvido_SobreviveAoDescarteDoDocumentoDeOrigem()
    {
        DadoResolvido dado;
        using (JsonDocument documento = JsonDocument.Parse("\"MASCULINO\""))
        {
            dado = DadoResolvido.Resolvido(documento.RootElement);
        }

        PredicadoDnf predicado = Predicado((1, Categorica("SEXO", Operador.Igual, StringJson("MASCULINO"))));

        Action avaliar = () => predicado.Avaliar(Estados(("SEXO", dado)));

        avaliar.Should().NotThrow<ObjectDisposedException>(
            "o valor é clonado na construção — sem isso, o dado ficaria preso ao tempo de vida do documento que o produziu");
        predicado.Avaliar(Estados(("SEXO", dado))).Should().Be(Ternario.Verdadeiro);
    }

    [Fact(DisplayName = "Cláusula E com VERDADEIRO e NAO_APLICAVEL resolve Falso — o não-aplicável colapsa, não é ignorado")]
    public void Clausula_VerdadeiroComNaoAplicavel_Falso()
    {
        PredicadoDnf predicado = Predicado(
            (1, Booleana("EGRESSO_ESCOLA_PUBLICA", true)),
            (1, Categorica("CONCORRER_Q", Operador.Igual, StringJson("SIM"))));

        Ternario resultado = predicado.Avaliar(Estados(
            ("EGRESSO_ESCOLA_PUBLICA", DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(true))),
            ("CONCORRER_Q", DadoResolvido.NaoAplicavel())));

        resultado.Should().Be(
            Ternario.Falso,
            "sem o colapso o átomo não-aplicável seria ignorado e a cláusula resolveria verdadeiro por um opt-in que nem foi perguntado");
    }

    [Fact(DisplayName = "Cláusula E com NAO_APLICAVEL e INDETERMINADO resolve Falso — o não-aplicável é definitivo e vence a pendência")]
    public void Clausula_NaoAplicavelComIndeterminado_Falso()
    {
        PredicadoDnf predicado = Predicado(
            (1, Categorica("CONCORRER_Q", Operador.Igual, StringJson("SIM"))),
            (1, Booleana("PCD", true)));

        Ternario resultado = predicado.Avaliar(Estados(
            ("CONCORRER_Q", DadoResolvido.NaoAplicavel()),
            ("PCD", DadoResolvido.Indeterminado())));

        resultado.Should().Be(
            Ternario.Falso,
            "a cláusula já é impossível pelo átomo não-aplicável — esperar a resposta pendente do outro dado não mudaria o resultado");
    }

    [Fact(DisplayName = "DNF misto: cláusula não-aplicável e cláusula pendente resolvem Indeterminado — os dois estados não colapsam num só")]
    public void Dnf_ClausulaNaoAplicavelComClausulaIndeterminada_Indeterminado()
    {
        PredicadoDnf predicado = Predicado(
            (1, Categorica("CONCORRER_Q", Operador.Igual, StringJson("SIM"))),
            (2, Booleana("PCD", true)));

        Ternario resultado = predicado.Avaliar(Estados(
            ("CONCORRER_Q", DadoResolvido.NaoAplicavel()),
            ("PCD", DadoResolvido.Indeterminado())));

        resultado.Should().Be(
            Ternario.Indeterminado,
            "a primeira cláusula está resolvida em falso, mas a segunda ainda pode virar verdadeira quando o candidato responder");
    }

    [Fact(DisplayName = "O estado vem do discriminador, não da ausência de valor: dois dados sem valor levam a resultados opostos")]
    public void Estado_VemDoDiscriminador_NaoDaAusenciaDeValor()
    {
        PredicadoDnf predicado = Predicado((1, Categorica("CONCORRER_PCD", Operador.Igual, StringJson("SIM"))));

        Ternario naoAplicavel = predicado.Avaliar(Estados(("CONCORRER_PCD", DadoResolvido.NaoAplicavel())));
        Ternario indeterminado = predicado.Avaliar(Estados(("CONCORRER_PCD", DadoResolvido.Indeterminado())));

        naoAplicavel.Should().Be(Ternario.Falso, "não se aplica — a exigência que depende disso fica dispensada em definitivo");
        indeterminado.Should().Be(Ternario.Indeterminado, "aplica-se e ainda não foi respondido — a exigência segue pendente");
        naoAplicavel.Should().NotBe(indeterminado, "os dois carregam valor nulo e mesmo assim decidem coisas opostas");
    }
}
