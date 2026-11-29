namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ValueObjects;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>
/// A declaração de quem pode recorrer: as três opções, a recusa do ausente e do desconhecido com mensagens diferentes e o mesmo
/// motivo, e a posição dela na sequência das oito conferências dos parâmetros do recurso.
/// </summary>
public sealed class QuemPodeRecorrerDosParametrosDoRecursoTests
{
    private const string Opcoes =
        "todos os que participaram do ato, cada candidato contra o próprio resultado ou só quem teve resultado desfavorável.";

    private static readonly ParametrosDeclaradosDoRecurso Valido = ParametrosDoRecursoDeTeste.Declarados(48m, UnidadePrazo.Horas);

    private static (MotivoDaRecusaDosParametros Motivo, string Campo)[] Recusas(ParametrosDeclaradosDoRecurso declarados) =>
        [.. declarados.Conferir().Recusas.Select(static recusa => (recusa.Motivo, recusa.Campo))];

    [Theory(DisplayName = "Cada código de quem pode recorrer é conferido no membro correspondente")]
    [InlineData("TODOS_OS_PARTICIPANTES_DO_ATO", QuemPodeRecorrer.TodosOsParticipantesDoAto)]
    [InlineData("CADA_UM_CONTRA_O_PROPRIO_RESULTADO", QuemPodeRecorrer.CadaUmContraOProprioResultado)]
    [InlineData("SO_QUEM_TEVE_RESULTADO_DESFAVORAVEL", QuemPodeRecorrer.SoQuemTeveResultadoDesfavoravel)]
    public void QuemPodeRecorrer_ConferidoPeloCodigo(string codigo, QuemPodeRecorrer esperado) =>
        (Valido with { QuemPodeRecorrer = codigo }).Conferir().Conferidos!.QuemPodeRecorrer.Should().Be(esperado);

    [Theory(DisplayName = "Quem pode recorrer ausente ou desconhecido é recusado, cada um com a mensagem própria e o mesmo motivo")]
    [InlineData(null, "Declare quem pode recorrer: " + Opcoes)]
    [InlineData("todos", "A opção de quem pode recorrer não é uma das aceitas: " + Opcoes)]
    public void QuemPodeRecorrerNaoDeclarado(string? codigo, string mensagem)
    {
        RecusaDosParametrosDoRecurso recusa = (Valido with { QuemPodeRecorrer = codigo }).Conferir().Recusas.Single();

        recusa.Motivo.Should().Be(MotivoDaRecusaDosParametros.QuemPodeRecorrerNaoDeclarado);
        recusa.Campo.Should().Be("quemPodeRecorrer");
        recusa.Mensagem.Should().Be(mensagem);
    }

    [Theory(DisplayName = "Código de quem pode recorrer vazio, em minúsculas, com espaço ou numérico é recusado")]
    [InlineData("")]
    [InlineData("todos_os_participantes_do_ato")]
    [InlineData(" TODOS_OS_PARTICIPANTES_DO_ATO")]
    [InlineData("1")]
    public void QuemPodeRecorrer_ForaDoFormatoDoCodigo_Recusado(string codigo) =>
        Recusas(Valido with { QuemPodeRecorrer = codigo })
            .Should().Equal((MotivoDaRecusaDosParametros.QuemPodeRecorrerNaoDeclarado, "quemPodeRecorrer"));

    [Fact(DisplayName = "A mensagem da recusa de quem pode recorrer não repete o valor recebido")]
    public void Mensagem_NaoRepeteOValorRecebido() =>
        (Valido with { QuemPodeRecorrer = "valorEstranho" }).Conferir().Recusas.Single().Mensagem
            .Should().NotContain("valorEstranho");

    [Fact(DisplayName = "Sem instância superior declarada: interposição, instância superior ausente, efeito, quem pode recorrer e guarda, nesta ordem")]
    public void Sequencia_InstanciaSuperiorAusente() =>
        Recusas(new ParametrosDeclaradosDoRecurso(
            new PrazoDeclarado(0m, "DIAS"), AdmiteInstanciaSuperior: null, PrazoDeclarado.Ausente,
            EfeitoSuspensivo: null, QuemPodeRecorrer: null, GuardaDaVaga: "talvez", FormularioCodigo: "invalido"))
            .Should().Equal(
                (MotivoDaRecusaDosParametros.PrazoNaoPositivo, "prazoValor"),
                (MotivoDaRecusaDosParametros.InstanciaSuperiorNaoDeclarada, "admiteInstanciaSuperior"),
                (MotivoDaRecusaDosParametros.EfeitoSuspensivoNaoDeclarado, "efeitoSuspensivo"),
                (MotivoDaRecusaDosParametros.QuemPodeRecorrerNaoDeclarado, "quemPodeRecorrer"),
                (MotivoDaRecusaDosParametros.GuardaDaVagaNaoDeclaravel, "guardaDaVaga"),
                (MotivoDaRecusaDosParametros.FormularioDoRecursoComFormatoInvalido, "formularioCodigo"));

    [Fact(DisplayName = "Sem instância superior, com prazo da 2ª instância: interposição, efeito, quem pode recorrer, guarda e prazo da 2ª instância, nesta ordem")]
    public void Sequencia_SemInstanciaSuperiorComPrazoDaSegundaInstancia() =>
        Recusas(new ParametrosDeclaradosDoRecurso(
            new PrazoDeclarado(0m, "DIAS"), AdmiteInstanciaSuperior: false, new PrazoDeclarado(1m, "DIAS_UTEIS"),
            EfeitoSuspensivo: null, QuemPodeRecorrer: null, GuardaDaVaga: "talvez", FormularioCodigo: "invalido"))
            .Should().Equal(
                (MotivoDaRecusaDosParametros.PrazoNaoPositivo, "prazoValor"),
                (MotivoDaRecusaDosParametros.EfeitoSuspensivoNaoDeclarado, "efeitoSuspensivo"),
                (MotivoDaRecusaDosParametros.QuemPodeRecorrerNaoDeclarado, "quemPodeRecorrer"),
                (MotivoDaRecusaDosParametros.GuardaDaVagaNaoDeclaravel, "guardaDaVaga"),
                (MotivoDaRecusaDosParametros.PrazoSegundaInstanciaSemInstanciaSuperior, "prazoSegundaInstanciaValor"),
                (MotivoDaRecusaDosParametros.FormularioDoRecursoComFormatoInvalido, "formularioCodigo"));

    [Fact(DisplayName = "Com instância superior e sem o prazo da 2ª instância, guardando nada: interposição, efeito, quem pode recorrer, prazo da 2ª instância e não guardar")]
    public void Sequencia_InstanciaSuperiorSemPrazoENaoGuarda() =>
        Recusas(new ParametrosDeclaradosDoRecurso(
            new PrazoDeclarado(0m, "DIAS"), AdmiteInstanciaSuperior: true, PrazoDeclarado.Ausente,
            EfeitoSuspensivo: null, QuemPodeRecorrer: null, GuardaDaVaga: "NAO_GUARDA", FormularioCodigo: "invalido"))
            .Should().Equal(
                (MotivoDaRecusaDosParametros.PrazoNaoPositivo, "prazoValor"),
                (MotivoDaRecusaDosParametros.EfeitoSuspensivoNaoDeclarado, "efeitoSuspensivo"),
                (MotivoDaRecusaDosParametros.QuemPodeRecorrerNaoDeclarado, "quemPodeRecorrer"),
                (MotivoDaRecusaDosParametros.PrazoSegundaInstanciaNaoDeclarado, "prazoSegundaInstanciaValor"),
                (MotivoDaRecusaDosParametros.NaoGuardaComInstanciaSuperior, "guardaDaVaga"),
                (MotivoDaRecusaDosParametros.FormularioDoRecursoComFormatoInvalido, "formularioCodigo"));
}
