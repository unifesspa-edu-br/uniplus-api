namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LeituraDosAssinantesDaConfiguracaoTests
{
    private readonly IAssinanteReader _assinantes = Substitute.For<IAssinanteReader>();
    private readonly IUnidadeReader _unidades = Substitute.For<IUnidadeReader>();

    [Fact]
    public async Task LerAsync_SemListaAlterada_NaoConsultaOsLeitores()
    {
        FaseCronograma fase = Fase(["conta-ficticia-a"]);
        CadastroDosAssinantes resultado = await new LeituraDosAssinantesDaConfiguracao(_assinantes, _unidades).LerAsync([fase], [fase], CancellationToken.None);
        resultado.FoiLido.Should().BeFalse();
        await _assinantes.DidNotReceiveWithAnyArgs().ListarPorCodigosAsync(default!, default);
        await _unidades.DidNotReceiveWithAnyArgs().ObterPorIdSemCacheAsync(default, default);
    }

    [Fact]
    public async Task LerAsync_ListasComRepeticao_ConsultaCodigosDistintosEPreservaInativa()
    {
        FaseCronograma fase = Fase(["conta-ficticia-a", "conta-ficticia-a", "conta-ficticia-ausente"]);
        _assinantes.ListarPorCodigosAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([new AssinanteView("conta-ficticia-a", "Pessoa fictícia", UnidadesDeTeste.Ceps.OrigemId, false, false)]);
        CadastroDosAssinantes resultado = await new LeituraDosAssinantesDaConfiguracao(_assinantes, _unidades).LerAsync(null, [fase], CancellationToken.None);
        resultado.FoiLido.Should().BeTrue();
        resultado.FasesConferidas.Should().ContainSingle().Which.Should().Be(fase.Id);
        resultado.Pessoas.Should().ContainSingle().Which.Value.Ativa.Should().BeFalse();
        resultado.Estrutura.TentaObterSuperior(UnidadesDeTeste.Ceps.OrigemId, out _).Should().BeFalse();
        await _assinantes.Received(1).ListarPorCodigosAsync(Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Count == 2), Arg.Any<CancellationToken>());
        await _unidades.Received(1).ObterPorIdSemCacheAsync(UnidadesDeTeste.Ceps.OrigemId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LerAsync_CodigoComCaractereNulo_NaoEnviaCodigoAoCadastro()
    {
        FaseCronograma fase = Fase(["a\0b", "conta-ficticia-a"]);
        CadastroDosAssinantes resultado = await new LeituraDosAssinantesDaConfiguracao(_assinantes, _unidades).LerAsync(null, [fase], CancellationToken.None);
        resultado.Pessoas.Should().NotContainKey("a\0b");
        await _assinantes.Received(1).ListarPorCodigosAsync(
            Arg.Is<IReadOnlyCollection<string>>(codigos => codigos.Count == 1 && codigos.Contains("conta-ficticia-a")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LerAsync_HierarquiaComCiclo_ConservaAsUnidadesELimitaAsConsultas()
    {
        Guid unidade = UnidadesDeTeste.Ceps.OrigemId;
        Guid superior = Guid.NewGuid();
        _unidades.ObterPorIdSemCacheAsync(unidade, Arg.Any<CancellationToken>()).Returns(Unidade(unidade, superior));
        _unidades.ObterPorIdSemCacheAsync(superior, Arg.Any<CancellationToken>()).Returns(Unidade(superior, unidade));
        CadastroDosAssinantes resultado = await new LeituraDosAssinantesDaConfiguracao(_assinantes, _unidades)
            .LerAsync(null, [Fase(["conta-ficticia-a"])], CancellationToken.None);
        resultado.Estrutura.TentaObterSuperior(unidade, out Guid? acima).Should().BeTrue();
        acima.Should().Be(superior);
        resultado.Estrutura.TentaObterSuperior(superior, out Guid? retorno).Should().BeTrue();
        retorno.Should().Be(unidade);
        await _unidades.Received(1).ObterPorIdSemCacheAsync(unidade, Arg.Any<CancellationToken>());
        await _unidades.Received(1).ObterPorIdSemCacheAsync(superior, Arg.Any<CancellationToken>());
        await _unidades.DidNotReceiveWithAnyArgs().ListarAtivasAsync(default);
        await _unidades.DidNotReceiveWithAnyArgs().ObterPorIdAsync(default, default);
    }

    [Fact]
    public void PessoaDoCadastro_Projecao_SoContemDadosDaConferencia() =>
        System.Text.Json.JsonSerializer.Serialize(new PessoaDoCadastroDeAssinantes("conta-ficticia-a", "Pessoa fictícia", Guid.Empty, true, true))
            .Should().NotContain("Cpf").And.NotContain("Email").And.NotContain("Telefone");

    private static UnidadeView Unidade(Guid id, Guid superior) =>
        new(id, "UND", "UNIDADE", "unidade", "Unidade fictícia", null, "ADMINISTRATIVA", false, superior);

    private static FaseCronograma Fase(string[] codigos) => FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "FASE", OrigemDataFase.NaExecucao, false, false, false, false),
        new DecisoesDeCronogramaDaFase(1, null, null, UnidadesDeTeste.Ceps), new PublicacoesDaFase([], null), [], codigos).Value!;
}
