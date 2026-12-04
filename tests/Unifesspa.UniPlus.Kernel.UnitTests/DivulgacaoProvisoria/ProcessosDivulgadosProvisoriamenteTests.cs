namespace Unifesspa.UniPlus.Kernel.UnitTests.DivulgacaoProvisoria;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.DivulgacaoProvisoria;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

public sealed class ProcessosDivulgadosProvisoriamenteTests
{
    [Fact]
    public void Todos_Psr2027_ContemDadosDoEdital()
    {
        ProcessoDivulgadoProvisoriamente p = ProcessosDivulgadosProvisoriamente.Todos[0];
        p.IdentificadorLegivel.Should().Be("psr-2027-edital-50");
        p.Nome.Should().Be("Processo Seletivo Regular - PSR/2027");
        p.NumeroDoEdital.Should().Be("50/2026");
        p.TotalDeVagas.Should().Be(1330);
        p.InscricoesDe.Should().Be(new DateTimeOffset(2026, 12, 11, 0, 0, 0, TimeSpan.FromHours(-3)));
        p.InscricoesAte.Should().Be(new DateTimeOffset(2027, 1, 11, 23, 59, 0, TimeSpan.FromHours(-3)));
        p.DataDoEdital.Should().Be(new DateOnly(2026, 12, 4));
        p.ChaveDoEditalNoAcervo.Should().Be("editais/2026/ceps/edital/psr-2027/edital-50-2026.pdf");
        p.TamanhoDoEditalEmBytes.Should().Be(950697);
        p.ResumoSha256DoEdital.Should().Be("c90f5827a437e571218c46a950ded55a85ee450e23e7b1b5970e59ea387b8d83");
        p.OpcoesDeCurso.Should().Be(2);
        ConferirIdsPsr(p);
    }

    [Fact]
    public void Todos_Medicina2027_ContemDadosDoEdital()
    {
        ProcessoDivulgadoProvisoriamente p = ProcessosDivulgadosProvisoriamente.Todos[1];
        p.IdentificadorLegivel.Should().Be("medicina-2027-edital-51");
        p.Nome.Should().Be("Processo Seletivo Regular para o curso de Medicina 2027");
        p.NumeroDoEdital.Should().Be("51/2026");
        p.TotalDeVagas.Should().Be(30);
        p.InscricoesDe.Should().Be(new DateTimeOffset(2026, 12, 16, 0, 0, 0, TimeSpan.FromHours(-3)));
        p.InscricoesAte.Should().Be(new DateTimeOffset(2027, 1, 16, 23, 59, 0, TimeSpan.FromHours(-3)));
        p.DataDoEdital.Should().Be(new DateOnly(2026, 12, 4));
        p.ChaveDoEditalNoAcervo.Should().Be("editais/2026/ceps/edital/psr-medicina-2027/edital-51-2026.pdf");
        p.TamanhoDoEditalEmBytes.Should().Be(890299);
        p.ResumoSha256DoEdital.Should().Be("9254b2df98b6a7a61d2d1a3f09c76ec2616fc88977efac2b33ad786c78f1033e");
        p.OpcoesDeCurso.Should().Be(1);
        ConferirIdsMedicina(p);
    }

    private static void ConferirIdsPsr(ProcessoDivulgadoProvisoriamente p)
    {
        p.ProcessoSeletivoId.Should().Be(Guid.Parse("50000000-2026-4000-8000-000000000001"));
        p.AtoDoEditalId.Should().Be(Guid.Parse("50000000-2026-4000-8000-000000000002"));
        p.DocumentoDoEditalId.Should().Be(Guid.Parse("50000000-2026-4000-8000-000000000003"));
    }

    private static void ConferirIdsMedicina(ProcessoDivulgadoProvisoriamente p)
    {
        p.ProcessoSeletivoId.Should().Be(Guid.Parse("51000000-2026-4000-8000-000000000001"));
        p.AtoDoEditalId.Should().Be(Guid.Parse("51000000-2026-4000-8000-000000000002"));
        p.DocumentoDoEditalId.Should().Be(Guid.Parse("51000000-2026-4000-8000-000000000003"));
    }

    [Fact]
    public void Todos_ComProcessosProvisorios_PreservaIdentidadesEOrdem()
    {
        IReadOnlyList<ProcessoDivulgadoProvisoriamente> processos = ProcessosDivulgadosProvisoriamente.Todos;
        processos.Select(p => p.IdentificadorLegivel).Should().Equal("psr-2027-edital-50", "medicina-2027-edital-51");
        processos.Should().OnlyContain(p => FormatoKebab.TemFormatoValido(p.IdentificadorLegivel) && FormatoKebab.TemComprimentoValido(p.IdentificadorLegivel));
        processos.SelectMany(p => new[] { p.ProcessoSeletivoId, p.AtoDoEditalId, p.DocumentoDoEditalId }).Should().OnlyHaveUniqueItems().And.NotContain(Guid.Empty);
        processos.Should().OnlyContain(p => p.InscricoesDe.Offset == TimeSpan.FromHours(-3) && p.InscricoesAte.Offset == TimeSpan.FromHours(-3));
    }

    [Fact]
    public void Consultas_ComIdentidadeConhecidaOuDesconhecida_EncontramApenasConhecidas()
    {
        foreach (ProcessoDivulgadoProvisoriamente processo in ProcessosDivulgadosProvisoriamente.Todos)
        {
            ProcessosDivulgadosProvisoriamente.PorIdentificador(processo.IdentificadorLegivel).Should().Be(processo);
            ProcessosDivulgadosProvisoriamente.PorProcessoSeletivoId(processo.ProcessoSeletivoId).Should().Be(processo);
        }

        ProcessosDivulgadosProvisoriamente.PorIdentificador(null).Should().BeNull();
        ProcessosDivulgadosProvisoriamente.PorIdentificador("desconhecido").Should().BeNull();
        ProcessosDivulgadosProvisoriamente.PorProcessoSeletivoId(Guid.Empty).Should().BeNull();
    }
}
