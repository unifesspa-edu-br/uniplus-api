namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

public sealed class ItensDaAnaliseTests
{
    private static readonly Guid ExigenciaId = Guid.Parse("01990000-0000-7000-8000-000000000021");
    private static readonly Guid OutraExigenciaId = Guid.Parse("01990000-0000-7000-8000-000000000022");

    [Theory]
    [InlineData(true, false, true, true)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, true, true)]
    [InlineData(false, false, true, true)]
    [InlineData(false, true, true, true)]
    public void DaEtapa_DocumentoComArquivoOuObrigatorioNaoDispensado_FormaItemQueDizSeFoiApresentado(
        bool obrigatoria, bool dispensada, bool temArquivo, bool apresentado)
    {
        ItensDaAnalise analise = DaEtapa(Exigencia() with { Obrigatoria = obrigatoria, Dispensada = dispensada, TemArquivo = temArquivo });

        ItemDaAnalise item = analise.ADecidir.Should().ContainSingle().Subject;
        item.Apresentado.Should().Be(apresentado);
        item.ItemId.Should().Be(ItemDaAnalise.IdentificadorDe(ParecerDeTeste.AvaliacaoId, ExigenciaId, null));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void DaEtapa_FacultativaOuDispensadaSemArquivo_NaoFormaItem(bool obrigatoria, bool dispensada) =>
        DaEtapa(Exigencia() with { Obrigatoria = obrigatoria, Dispensada = dispensada, TemArquivo = false }).ADecidir.Should().BeEmpty();

    [Fact]
    public void DaEtapa_ExigenciaSemEtapa_FicaForaDaBanca() =>
        DaEtapa(Exigencia() with { EtapaId = null }).ADecidir.Should().BeEmpty();

    [Fact]
    public void DaEtapa_ExigenciaDeOutraEtapa_FicaForaDaBanca() =>
        DaEtapa(Exigencia() with { EtapaId = Guid.Parse("01990000-0000-7000-8000-000000000029") }).ADecidir.Should().BeEmpty();

    [Fact]
    public void DaEtapa_MesmaExigenciaDeDuasPessoasDaFamilia_FormaDoisItensNaOrdemDoComprovante()
    {
        ItensDaAnalise analise = DaEtapa(
            Exigencia() with { OcorrenciaId = "pessoa-2" }, Exigencia() with { OcorrenciaId = "pessoa-1" }, Exigencia() with { ExigenciaId = OutraExigenciaId });

        analise.ADecidir.Select(static item => (item.ExigenciaId, item.OcorrenciaId)).Should().Equal(
            (ExigenciaId, "pessoa-2"), (ExigenciaId, "pessoa-1"), (OutraExigenciaId, null));
        analise.ADecidir.Select(static item => item.ItemId).Should().OnlyHaveUniqueItems();
    }

    private static ExigenciaDoCadastro Exigencia() => ParecerDeTeste.Exigencia(ExigenciaId);

    private static ItensDaAnalise DaEtapa(params ExigenciaDoCadastro[] exigencias) =>
        ItensDaAnalise.DaEtapa(ParecerDeTeste.EtapaDaBancaId, ParecerDeTeste.AvaliacaoId, exigencias);
}
