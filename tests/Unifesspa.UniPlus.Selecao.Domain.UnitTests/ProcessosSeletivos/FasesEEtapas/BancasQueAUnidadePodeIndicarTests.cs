namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class BancasQueAUnidadePodeIndicarTests
{
    private static readonly Guid A = Guid.NewGuid();
    private static readonly Guid B = Guid.NewGuid();
    private static readonly Guid C = Guid.NewGuid();

    [Fact]
    public void PeloEdital_ComBancasDedicadas_PermiteTodas() =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A, B], true, null, ParecerDaDecisaoContestada.SemParecer)
            .Should().BeEquivalentTo(new[] { A, B });

    [Theory]
    [InlineData(SituacaoDoParecerDaDecisao.Conhecido)]
    [InlineData(SituacaoDoParecerDaDecisao.SemParecer)]
    [InlineData(SituacaoDoParecerDaDecisao.Desconhecido)]
    public void PeloEdital_SemDeclaracaoEUmaBanca_PermiteUnicaBanca(SituacaoDoParecerDaDecisao situacao) =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A], false, null, Parecer(situacao, A))
            .Should().BeEquivalentTo(new[] { A });

    [Fact]
    public void PeloEdital_SemDeclaracaoEVariasBancasComParecerConhecido_PermiteOutrasBancas() =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A, B, C], false, null, Parecer(SituacaoDoParecerDaDecisao.Conhecido, A))
            .Should().BeEquivalentTo(new[] { B, C });

    [Fact]
    public void PeloEdital_SemDeclaracaoEVariasBancasComParecerDesconhecido_NaoPermiteBancas() =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A, B], false, null, ParecerDaDecisaoContestada.Desconhecido)
            .Should().BeEmpty();

    [Fact]
    public void PeloEdital_SemDeclaracaoEVariasBancasSemParecer_NaoPermiteBancas() =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A, B], false, null, ParecerDaDecisaoContestada.SemParecer)
            .Should().BeEmpty();

    [Fact]
    public void PeloEdital_ComPropriaBancaEParecerConhecido_PermiteBancaDoParecer() =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A, B], false, BancaQueJulgaORecurso.PropriaBanca, Parecer(SituacaoDoParecerDaDecisao.Conhecido, A))
            .Should().BeEquivalentTo(new[] { A });

    [Fact]
    public void PeloEdital_ComOutraBancaEParecerConhecido_PermiteOutrasBancas() =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A, B, C], false, BancaQueJulgaORecurso.OutraBancaDaAnalise, Parecer(SituacaoDoParecerDaDecisao.Conhecido, A))
            .Should().BeEquivalentTo(new[] { B, C });

    [Theory]
    [InlineData(BancaQueJulgaORecurso.PropriaBanca)]
    [InlineData(BancaQueJulgaORecurso.OutraBancaDaAnalise)]
    public void PeloEdital_ComDeclaracaoEParecerDesconhecido_NaoPermiteBancas(BancaQueJulgaORecurso declaracao) =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A, B], false, declaracao, ParecerDaDecisaoContestada.Desconhecido)
            .Should().BeEmpty();

    [Fact]
    public void PeloEdital_SemParecerComPropriaBancaEUmaBanca_PermiteUnicaBanca() =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A], false, BancaQueJulgaORecurso.PropriaBanca, ParecerDaDecisaoContestada.SemParecer)
            .Should().BeEquivalentTo(new[] { A });

    [Theory]
    [InlineData(BancaQueJulgaORecurso.PropriaBanca)]
    [InlineData(BancaQueJulgaORecurso.OutraBancaDaAnalise)]
    public void PeloEdital_SemParecerComDeclaracaoEVariasBancas_NaoPermiteBancas(BancaQueJulgaORecurso declaracao) =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A, B], false, declaracao, ParecerDaDecisaoContestada.SemParecer)
            .Should().BeEmpty();

    [Fact]
    public void PeloEdital_SemParecerComOutraBancaEUmaBanca_NaoPermiteBancas() =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A], false, BancaQueJulgaORecurso.OutraBancaDaAnalise, ParecerDaDecisaoContestada.SemParecer)
            .Should().BeEmpty();

    [Fact]
    public void PeloEdital_ComPropriaBancaDoParecerForaDaLista_NaoPermiteBancas() =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A, B], false, BancaQueJulgaORecurso.PropriaBanca, Parecer(SituacaoDoParecerDaDecisao.Conhecido, C))
            .Should().BeEmpty();

    [Fact]
    public void PeloEdital_ComOutraBancaDoParecerForaDaLista_PermiteTodas() =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A, B], false, BancaQueJulgaORecurso.OutraBancaDaAnalise, Parecer(SituacaoDoParecerDaDecisao.Conhecido, C))
            .Should().BeEquivalentTo(new[] { A, B });

    [Fact]
    public void PeloEdital_ComListaVazia_NaoPermiteBancas() =>
        BancasQueAUnidadePodeIndicar.PeloEdital([], false, BancaQueJulgaORecurso.PropriaBanca, ParecerDaDecisaoContestada.SemParecer)
            .Should().BeEmpty();

    [Theory]
    [InlineData(SituacaoDoParecerDaDecisao.Conhecido)]
    [InlineData(SituacaoDoParecerDaDecisao.SemParecer)]
    [InlineData(SituacaoDoParecerDaDecisao.Desconhecido)]
    public void PeloEdital_ComBancasDedicadas_IgnoraParecer(SituacaoDoParecerDaDecisao situacao) =>
        BancasQueAUnidadePodeIndicar.PeloEdital([A, B], true, BancaQueJulgaORecurso.PropriaBanca, Parecer(situacao, C))
            .Should().BeEquivalentTo(new[] { A, B });

    private static ParecerDaDecisaoContestada Parecer(SituacaoDoParecerDaDecisao situacao, Guid banca) => situacao switch
    {
        SituacaoDoParecerDaDecisao.Conhecido => ParecerDaDecisaoContestada.Conhecido(
            new UltimoParecer(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), banca, DateTimeOffset.UnixEpoch)),
        SituacaoDoParecerDaDecisao.SemParecer => ParecerDaDecisaoContestada.SemParecer,
        _ => ParecerDaDecisaoContestada.Desconhecido,
    };
}
