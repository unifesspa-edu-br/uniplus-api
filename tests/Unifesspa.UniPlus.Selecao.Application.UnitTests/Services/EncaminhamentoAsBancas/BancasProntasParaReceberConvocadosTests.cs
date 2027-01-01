namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.EncaminhamentoAsBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.EncaminhamentoAsBancas;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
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
    private readonly Guid _processo = Guid.CreateVersion7();
    private readonly Guid _fase = Guid.CreateVersion7();
    private readonly IComposicaoDaBancaRepository _composicoes = Substitute.For<IComposicaoDaBancaRepository>();
    private readonly ICadastroDaBancaRepository _cadastros = Substitute.For<ICadastroDaBancaRepository>();
    private readonly Dictionary<Guid, ComposicaoDaBanca> _lidas = [];

    public BancasProntasParaReceberConvocadosTests() => _composicoes
        .ListarParaLeituraAsync(_processo, _fase, null, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(_lidas);

    [Fact(DisplayName = "Só está pronta a banca com todos os titulares e a presidência que o edital exige")]
    public async Task Dentre_SoAsCompletas()
    {
        BancaDaAnalise completa = BancaCom(("a", FuncaoNaBanca.Presidencia), ("b", FuncaoNaBanca.Integrante));
        BancaDaAnalise semUmTitular = BancaCom(("a", FuncaoNaBanca.Presidencia));
        BancaDaAnalise semPresidencia = BancaCom(("a", FuncaoNaBanca.Integrante), ("b", FuncaoNaBanca.Integrante));

        (await ProntasAsync(completa, semUmTitular, semPresidencia)).Should().BeEquivalentTo([completa.Id]);
    }

    [Fact(DisplayName = "A banca sem composição encontrada não está pronta")]
    public async Task Dentre_SemComposicao_NaoEstaPronta() => (await ProntasAsync(Banca())).Should().BeEmpty();

    [Fact(DisplayName = "A banca encerrada não recebe, mesmo completa, e é dita encerrada, e não incompleta")]
    public async Task Ler_Encerrada_NaoEstaPronta()
    {
        BancaDaAnalise aberta = BancaCom(("a", FuncaoNaBanca.Presidencia), ("b", FuncaoNaBanca.Integrante));
        BancaDaAnalise encerrada = BancaCom(("c", FuncaoNaBanca.Presidencia), ("d", FuncaoNaBanca.Integrante));
        _cadastros.ListarEncerradasAsync(_processo, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns(new HashSet<Guid> { encerrada.Id });

        CondicaoDasBancas condicao = await LerAsync(aberta, encerrada);

        condicao.Prontas.Should().BeEquivalentTo([aberta.Id]);
        condicao.Encerradas.Should().BeEquivalentTo([encerrada.Id]);
    }

    [Fact(DisplayName = "A condição traz a composição lida de cada banca, pronta ou não")]
    public async Task Ler_BancaIncompleta_TrazAComposicao()
    {
        BancaDaAnalise completa = BancaCom(("a", FuncaoNaBanca.Presidencia), ("b", FuncaoNaBanca.Integrante));
        BancaDaAnalise semUmTitular = BancaCom(("c", FuncaoNaBanca.Presidencia));

        CondicaoDasBancas condicao = await LerAsync(completa, semUmTitular);

        condicao.Composicoes.Should().BeEquivalentTo(_lidas);
    }

    [Theory(DisplayName = "A quantidade de leituras é a mesma para uma ou para muitas bancas")]
    [InlineData(1)]
    [InlineData(40)]
    public async Task Ler_QualquerQuantidade_LeTodasJuntas(int quantidade)
    {
        BancaDaAnalise[] bancas = [.. Enumerable.Range(0, quantidade).Select(_ => BancaCom(("a", FuncaoNaBanca.Presidencia), ("b", FuncaoNaBanca.Integrante)))];

        (await ProntasAsync(bancas)).Should().HaveCount(quantidade);
        _composicoes.ReceivedCalls().Should().ContainSingle();
        _cadastros.ReceivedCalls().Should().ContainSingle();
    }

    private Task<CondicaoDasBancas> LerAsync(params BancaDaAnalise[] bancas) => new BancasProntasParaReceberConvocados(_composicoes, _cadastros)
        .LerAsync(_processo, _fase, null, bancas, Agora, CancellationToken.None);

    private Task<IReadOnlySet<Guid>> ProntasAsync(params BancaDaAnalise[] bancas) =>
        new BancasProntasParaReceberConvocados(_composicoes, _cadastros).DentreAsync(_processo, _fase, null, bancas, Agora, CancellationToken.None);

    private BancaDaAnalise BancaCom(params (string Conta, FuncaoNaBanca Funcao)[] titulares)
    {
        BancaDaAnalise banca = Banca();
        _lidas[banca.Id] = new(banca.Id, [.. titulares.Select(titular => TitularesDeTeste.Titular(banca.Id, titular.Conta, Agora, titular.Funcao))], []);
        return banca;
    }

    private static BancaDaAnalise Banca() => new(Guid.CreateVersion7(), TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.Entrevista), [],
        FiltroDeModalidades.Ausente, new ComposicaoDeclarada(2, 2, 0, ExigePresidencia: true, AdmiteVice: false));
}
