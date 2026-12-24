namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class BancasProntasParaReceberConvocadosTests
{
    private static readonly DateTimeOffset Agora = new(2027, 2, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly PessoaDaBanca Autora = new("emissor", "autora");
    private readonly Guid _processo = Guid.CreateVersion7();
    private readonly Guid _fase = Guid.CreateVersion7();
    private readonly IComposicaoDaBancaRepository _composicoes = Substitute.For<IComposicaoDaBancaRepository>();

    [Fact(DisplayName = "Só está pronta a banca com todos os titulares e a presidência que o edital exige")]
    public async Task Dentre_SoAsCompletas()
    {
        BancaDaAnalise completa = BancaCom(Titular("a", FuncaoNaBanca.Presidencia), Titular("b"));
        BancaDaAnalise semUmTitular = BancaCom(Titular("a", FuncaoNaBanca.Presidencia));
        BancaDaAnalise semPresidencia = BancaCom(Titular("a"), Titular("b"));

        (await ProntasAsync(completa, semUmTitular, semPresidencia)).Should().BeEquivalentTo([completa.Id]);
    }

    [Fact(DisplayName = "A banca sem composição encontrada não está pronta")]
    public async Task Dentre_SemComposicao_NaoEstaPronta() => (await ProntasAsync(Banca())).Should().BeEmpty();

    private Task<IReadOnlySet<Guid>> ProntasAsync(params BancaDaAnalise[] bancas) =>
        new BancasProntasParaReceberConvocados(_composicoes).DentreAsync(_processo, _fase, null, bancas, Agora, CancellationToken.None);

    private BancaDaAnalise BancaCom(params Func<Guid, DesignacaoNaBanca>[] titulares)
    {
        BancaDaAnalise banca = Banca();
        ComposicaoDaBanca composicao = new(banca.Id, [.. titulares.Select(titular => titular(banca.Id))], []);
        _composicoes.ObterParaLeituraAsync(_processo, _fase, null, banca.Id, Arg.Any<CancellationToken>()).Returns(composicao);
        return banca;
    }

    private static BancaDaAnalise Banca() => new(Guid.CreateVersion7(), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), [],
        FiltroDeModalidades.Ausente, new ComposicaoDeclarada(2, 2, 0, ExigePresidencia: true, AdmiteVice: false));

    private static Func<Guid, DesignacaoNaBanca> Titular(string conta, FuncaoNaBanca funcao = FuncaoNaBanca.Integrante) => banca =>
    {
        DesignacaoNaBanca designacao = DesignacaoNaBanca.Criar(
            banca, new("emissor", conta), TitularidadeNaBanca.Titular, funcao, Agora.AddDays(-30));
        designacao.Designar(Guid.CreateVersion7(), Guid.CreateVersion7(), Autora, Agora.AddDays(-30));
        return designacao;
    };
}
