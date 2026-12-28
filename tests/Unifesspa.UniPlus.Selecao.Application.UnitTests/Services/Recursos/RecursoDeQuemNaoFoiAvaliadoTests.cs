namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// O recurso de quem não concluiu o envio dos documentos, que nenhuma banca avaliou. A situação é a que a escolha da banca produz.
/// </summary>
public sealed class RecursoDeQuemNaoFoiAvaliadoTests
{
    private static readonly HashSet<Guid> NenhumaEncerrada = [];

    [Theory(DisplayName = "Com várias bancas e ninguém que avaliou, a unidade não recebe ação que seria sempre recusada")]
    [InlineData(null, FormaDeEncaminhamento.Automatica)]
    [InlineData(null, FormaDeEncaminhamento.Manual)]
    [InlineData(BancaQueJulgaORecurso.PropriaBanca, FormaDeEncaminhamento.Automatica)]
    [InlineData(BancaQueJulgaORecurso.PropriaBanca, FormaDeEncaminhamento.Manual)]
    [InlineData(BancaQueJulgaORecurso.OutraBancaDaAnalise, FormaDeEncaminhamento.Automatica)]
    [InlineData(BancaQueJulgaORecurso.OutraBancaDaAnalise, FormaDeEncaminhamento.Manual)]
    public async Task VariasBancas_NaoOfereceAcao(BancaQueJulgaORecurso? declaracao, FormaDeEncaminhamento modo)
    {
        CenarioSemBancaDedicada cenario = new(2, declaracao);
        RecursoDeChamadaParaAUnidade recurso = await LerSemEnvioAsync(cenario, modo);

        OpcoesDoRecursoSemBanca opcoes = OpcoesDoRecursoSemBanca.DaChamada(recurso, NenhumaEncerrada);

        opcoes.QuemEscolheABanca.Should().BeNull();
        (opcoes.PodeEncaminhar, opcoes.PodeIndicar, opcoes.BancasQuePodemReceber.Count).Should().Be((false, false, 0));
        ConferenciaDoEncaminhamentoPelaUnidade.Encaminhar(recurso).IsFailure.Should().BeTrue();
        cenario.Bancas.Should().OnlyContain(banca =>
            ConferenciaDoEncaminhamentoPelaUnidade.Indicar(recurso, banca.Id, NenhumaEncerrada).IsFailure);
    }

    [Fact(DisplayName = "Com uma só banca, que é a própria, a unidade a indica no modo manual")]
    public async Task UmaBanca_Manual_PermiteIndicar()
    {
        CenarioSemBancaDedicada cenario = new(1, BancaQueJulgaORecurso.PropriaBanca);
        RecursoDeChamadaParaAUnidade recurso = await LerSemEnvioAsync(cenario, FormaDeEncaminhamento.Manual);

        OpcoesDoRecursoSemBanca opcoes = OpcoesDoRecursoSemBanca.DaChamada(recurso, NenhumaEncerrada);

        opcoes.PodeIndicar.Should().BeTrue();
        opcoes.BancasQuePodemReceber.Should().BeEquivalentTo([cenario.Bancas[0].Id]);
    }

    [Fact(DisplayName = "Com uma só banca, que é a própria, o sistema a escolhe no modo automático")]
    public async Task UmaBanca_Automatico_PermiteEncaminhar()
    {
        CenarioSemBancaDedicada cenario = new(1, BancaQueJulgaORecurso.PropriaBanca);
        RecursoDeChamadaParaAUnidade recurso = await LerSemEnvioAsync(cenario, FormaDeEncaminhamento.Automatica);

        OpcoesDoRecursoSemBanca opcoes = OpcoesDoRecursoSemBanca.DaChamada(recurso, NenhumaEncerrada);

        opcoes.PodeEncaminhar.Should().BeTrue();
        opcoes.BancasQuePodemReceber.Should().BeEquivalentTo([cenario.Bancas[0].Id]);
    }

    private static Task<RecursoDeChamadaParaAUnidade> LerSemEnvioAsync(CenarioSemBancaDedicada cenario, FormaDeEncaminhamento modo)
    {
        cenario.SemEnvio();
        cenario.Modo(modo);
        return cenario.LerParaConsultaAsync();
    }
}
