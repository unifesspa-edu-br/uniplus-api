namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoBloqueioDaBanca;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoCadastroDasBancas;

/// <summary>O que a operação lê das bancas que a unidade cadastrou: a ordem, o encerramento, o lugar e a composição delas.</summary>
public sealed class LeituraDasBancasDaUnidadeTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly IOptions<TravaDoProcessoOptions> Opcoes = Options.Create(new TravaDoProcessoOptions());

    [Fact(DisplayName = "As bancas cadastradas vêm com a origem e o nome, na ordem do identificador quando o instante é o mesmo, com a encerrada e sem as de outro processo")]
    public async Task Listar_NaOrdemDoCadastro()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await CadastrarAsync(fixture, await CenarioDeDesignacaoEmBanca.SemearAsync(fixture));
        Guid origem = CenarioDeDesignacaoEmBanca.Banca(processo);
        Guid primeira = await CadastrarAsync(fixture, processo);
        Guid segunda = await CadastrarAsync(fixture, processo);
        await EncerrarAsync(fixture, processo, primeira);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        IReadOnlyList<BancaNoCadastroDaUnidade> bancas = await new ProcessoSeletivoRepository(contexto, TimeProvider.System, Opcoes)
            .ListarBancasNoCadastroDaUnidadeAsync(processo.Id);

        bancas.Should().Equal(new BancaNoCadastroDaUnidade(primeira, origem, "Banca A"), new BancaNoCadastroDaUnidade(segunda, origem, "Banca A"));
    }

    [Fact(DisplayName = "Só a banca encerrada do processo é dita encerrada")]
    public async Task ListarEncerradas_SoAEncerrada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid aberta = await CadastrarAsync(fixture, processo);
        Guid encerrada = await CadastrarAsync(fixture, processo);
        await EncerrarAsync(fixture, processo, encerrada);
        Guid[] pedidas = [CenarioDeDesignacaoEmBanca.Banca(processo), aberta, encerrada];
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CadastroDaBancaRepository cadastros = new(contexto);

        (await cadastros.ListarEncerradasAsync(processo.Id, pedidas, default)).Should().BeEquivalentTo([encerrada]);
        (await cadastros.ListarEncerradasAsync(Guid.CreateVersion7(), pedidas, default)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A composição de várias bancas vem de uma vez, cada designação na sua banca, com a cadastrada no lugar da origem")]
    public async Task ListarComposicoes_ACadastradaEstaNoLugarDaOrigem()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid origem = CenarioDeDesignacaoEmBanca.Banca(processo);
        Guid cadastrada = await CadastrarAsync(fixture, processo);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.AddRange(CenarioDeDesignacaoEmBanca.NovaDesignacao(origem), CenarioDeDesignacaoEmBanca.NovaDesignacao(cadastrada));
        await contexto.SaveChangesAsync();

        IReadOnlyDictionary<Guid, ComposicaoDaBanca> lidas = await new ComposicaoDaBancaRepository(contexto, Opcoes)
            .ListarParaLeituraAsync(processo.Id, processo.CronogramaFases.Single().Id, null, [origem, cadastrada, Guid.CreateVersion7()], default);

        lidas.Keys.Should().BeEquivalentTo([origem, cadastrada]);
        lidas.Should().OnlyContain(static lida => lida.Value.Designacoes.Single().BancaId == lida.Key);
    }

    [Fact(DisplayName = "Quem espera a trava da banca para encaminhar enxerga o encerramento gravado durante a espera")]
    public async Task ListarEncerradas_EncerradaDuranteAEspera_EnxergaOEncerramento()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo);
        await using TransacaoQueRetemBloqueios encerramento = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await Repositorio(encerramento, EsperaMaxima).TravarParaEncaminharAsync(processo.Id, [banca], default);
        await using TransacaoQueRetemBloqueios encaminhamento = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        Task espera = Repositorio(encaminhamento, EsperaMaxima).TravarParaEncaminharAsync(processo.Id, [banca], default);
        await AguardarBloqueioAsync(fixture.ConnectionString, encaminhamento.Contexto);

        await EncerrarEConfirmarAsync(encerramento, processo, banca);
        await espera.WaitAsync(EsperaMaxima);

        (await new CadastroDaBancaRepository(encaminhamento.Contexto).ListarEncerradasAsync(processo.Id, [banca], default))
            .Should().BeEquivalentTo([banca]);
    }

    private static async Task EncerrarEConfirmarAsync(TransacaoQueRetemBloqueios encerramento, ProcessoSeletivo processo, Guid banca)
    {
        (await ObterAsync(encerramento.Contexto, processo, banca)).Encerrar(Autora, Instante).IsSuccess.Should().BeTrue();
        await encerramento.Contexto.SaveChangesAsync();
        await encerramento.ConfirmarAsync();
    }

    [Theory(DisplayName = "Fora da fase ou do processo da origem, a cadastrada não é achada")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObterComposicao_ForaDoLugar_NaoAcha(bool noProcesso)
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid cadastrada = await CadastrarAsync(fixture, processo);
        Guid fase = processo.CronogramaFases.Single().Id;
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        ComposicaoDaBancaRepository composicoes = new(contexto, Opcoes);

        (await composicoes.ObterParaLeituraAsync(processo.Id, fase, null, cadastrada, default)).Should().NotBeNull();
        (await composicoes.ObterParaLeituraAsync(noProcesso ? processo.Id : Guid.CreateVersion7(), noProcesso ? Guid.CreateVersion7() : fase, null, cadastrada, default))
            .Should().BeNull();
    }
}
