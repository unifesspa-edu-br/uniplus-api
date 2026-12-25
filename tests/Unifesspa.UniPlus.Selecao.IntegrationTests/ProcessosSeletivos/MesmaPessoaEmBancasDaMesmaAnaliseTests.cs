namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Interceptors;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeBancasDaMesmaAnalise;

/// <summary>A mesma pessoa em duas bancas paralelas, com gravações simultâneas e com muitas bancas.</summary>
public sealed class MesmaPessoaEmBancasDaMesmaAnaliseTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const int Repeticoes = 10;

    [Fact(DisplayName = "De duas confirmações simultâneas que poriam a pessoa em duas bancas no mesmo horário, só uma passa")]
    public async Task Confirmar_AoMesmoTempo_HorariosCoincidem_SoUmaPassa()
    {
        for (int i = 0; i < Repeticoes; i++)
        {
            IReadOnlyList<string>[] recusas = await ConfirmarAsDuasAsync(Horas(8, 12), Horas(11, 15));

            recusas.OrderBy(static lista => lista.Count).Should().BeEquivalentTo(
                new string[][] { [], [ComposicaoDaBancaErrorCodes.TitularEmBancaParalela] }, static opcoes => opcoes.WithStrictOrdering());
        }
    }

    [Fact(DisplayName = "Duas confirmações simultâneas em bancas de horários diferentes passam as duas, sem impasse")]
    public async Task Confirmar_AoMesmoTempo_HorariosDiferentes_AsDuasPassam()
    {
        for (int i = 0; i < Repeticoes; i++)
        {
            (await ConfirmarAsDuasAsync(Horas(8, 12), Horas(12, 16))).Should().OnlyContain(static recusas => recusas.Count == 0);
        }
    }

    private static async Task<VinculosDaBanca> PrepararConfirmacaoEMudancaAsync(CenarioDeBancasDaMesmaAnalise cenario)
    {
        VinculosDaBanca cadastrada = await cenario.CadastrarAsync(Horas(14, 18));
        await cenario.DarHorarioABancaDoEditalAsync(Horas(8, 12));
        await cenario.DesignarAPessoaAsync(cenario.DoEdital);
        await cenario.PorAPessoaEmMontagemAsync(cadastrada);
        return cadastrada;
    }

    [Fact(DisplayName = "Da confirmação numa banca e da mudança simultânea dos períodos da outra para o mesmo horário, só uma passa")]
    public async Task ConfirmarEMudarPeriodos_AoMesmoTempo_SoUmaPassa()
    {
        for (int i = 0; i < Repeticoes; i++)
        {
            await using CenarioDeBancasDaMesmaAnalise cenario = await CenarioDeBancasDaMesmaAnalise.CriarAsync(fixture);
            VinculosDaBanca cadastrada = await PrepararConfirmacaoEMudancaAsync(cenario);
            await using TransacaoQueRetemBloqueios primeira = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
            await using TransacaoQueRetemBloqueios segunda = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
            IVerificadorDeAcesso acesso = ApoioDoBloqueioDaBanca.AcessoSincronizado(2);

            IReadOnlyList<string>[] recusas = await Task.WhenAll(
                cenario.ConfirmarAsync(primeira, cadastrada, acesso), cenario.MudarPeriodosAsync(segunda, cenario.DoEdital, acesso, Horas(13, 15)));

            recusas.SelectMany(static lista => lista).Should().ContainSingle()
                .Which.Should().BeOneOf(ComposicaoDaBancaErrorCodes.TitularEmBancaParalela, CadastroDaBancaErrorCodes.IntegranteComHorarioCoincidente);
        }
    }

    [Theory(DisplayName = "Ao mudar ao mesmo tempo os horários de paralelas de análises diferentes, a segunda espera e confere o gravado")]
    [InlineData(12, CadastroDaBancaErrorCodes.IntegranteComHorarioCoincidente)]
    [InlineData(15, null)]
    public async Task MudarPeriodos_ParalelasDeAnalisesDiferentes_ASegundaEsperaAPrimeira(int inicioDaSegunda, string? recusa)
    {
        await using CenarioDeBancasDaMesmaAnalise cenario = await CenarioDeBancasDaMesmaAnalise.CriarComDuasEntrevistasAsync(fixture);
        VinculosDaBanca queImporta = await cenario.EntrevistaQueImportaAsync();
        (await cenario.BancasQueIdentificamAsAnalisesAsync()).Should().Contain([cenario.DoEdital.BancaId, queImporta.BancaId]);
        await DarHorarioEAPessoaAsync(cenario, queImporta);

        IReadOnlyList<string> daSegunda = await MudarAsDuasAsync(cenario, queImporta, Horas(inicioDaSegunda, inicioDaSegunda + 4));

        string[] esperadas = recusa is null ? [] : [recusa];
        daSegunda.Should().Equal(esperadas);
        (await InicioGravadoAsync(cenario, cenario.DoEdital)).Should().Be(Dia.AddHours(10));
        (await InicioGravadoAsync(cenario, queImporta)).Should().Be(Dia.AddHours(recusa is null ? inicioDaSegunda : 14));
    }

    [Theory(DisplayName = "Quem atua em outra banca da análise no mesmo horário é recusado enquanto ela está aberta e aceito depois que ela encerra")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Confirmar_OutraBancaEncerrada_NaoContaComoAtuacao(bool comoSubstituta)
    {
        await using CenarioDeBancasDaMesmaAnalise cenario = await CenarioDeBancasDaMesmaAnalise.CriarAsync(fixture);
        VinculosDaBanca outra = await cenario.CadastrarAsync(Horas(8, 12));
        await cenario.DarHorarioABancaDoEditalAsync(Horas(8, 12));
        await (comoSubstituta ? cenario.PorAPessoaComoSubstitutaAsync(outra) : cenario.DesignarAPessoaAsync(outra));
        await cenario.PorAPessoaEmMontagemAsync(cenario.DoEdital);

        (await ConfirmarADoEditalAsync(cenario)).Should().Equal(ComposicaoDaBancaErrorCodes.TitularEmBancaParalela);
        await cenario.EncerrarBancaAsync(outra);
        (await ConfirmarADoEditalAsync(cenario)).Should().BeEmpty();
    }

    [Fact(DisplayName = "A confirmação envia ao banco a mesma quantidade de comandos com uma ou com quarenta outras bancas da análise")]
    public async Task Confirmar_ComMuitasBancas_NaoEnviaMaisComandos()
    {
        int comUma = await ComandosDaConfirmacaoAsync(outrasBancas: 1);
        int comQuarenta = await ComandosDaConfirmacaoAsync(outrasBancas: 40);

        comQuarenta.Should().Be(comUma);
    }

    private static async Task DarHorarioEAPessoaAsync(CenarioDeBancasDaMesmaAnalise cenario, VinculosDaBanca queImporta)
    {
        await cenario.DarHorarioABancaDoEditalAsync(Horas(8, 12));
        await cenario.DarHorarioAsync(queImporta, Horas(14, 18));
        await cenario.DesignarAPessoaAsync(cenario.DoEdital);
        await cenario.DesignarAPessoaAsync(queImporta);
    }

    // A primeira muda a banca do edital para 10h-14h e só confirma depois de a segunda já esperar o bloqueio dela.
    private async Task<IReadOnlyList<string>> MudarAsDuasAsync(
        CenarioDeBancasDaMesmaAnalise cenario, VinculosDaBanca daSegunda, PeriodoDeTrabalhoInformado periodoDaSegunda)
    {
        await using TransacaoQueRetemBloqueios primeira = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await using TransacaoQueRetemBloqueios segunda = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        (IVerificadorDeAcesso acesso, _, _, _) = ApoioDoBloqueioDaBanca.Colaboradores(primeira, cenario.DoEdital);
        (await cenario.AlterarPeriodosAsync(primeira, cenario.DoEdital, acesso, Horas(10, 14))).IsSuccess.Should().BeTrue();

        Task<IReadOnlyList<string>> mudancaDaSegunda = cenario.MudarPeriodosAsync(segunda, daSegunda, acesso, periodoDaSegunda);
        await ApoioDoBloqueioDaBanca.AguardarBloqueioAsync(
            fixture.ConnectionString, segunda.Contexto, pidBloqueador: ApoioDoBloqueioDaBanca.PidDoBackend(primeira.Contexto));
        await primeira.ConfirmarAsync();
        return await mudancaDaSegunda;
    }

    private async Task<DateTimeOffset> InicioGravadoAsync(CenarioDeBancasDaMesmaAnalise cenario, VinculosDaBanca banca)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        CadastroNaRevisao lido = (await new CadastroDaBancaRepository(contexto)
            .ListarParaLeituraAsync(cenario.Processo.ProcessoId, [banca.BancaId], default))[banca.BancaId];
        return lido.Cadastro.PeriodosDeTrabalho.Single().IniciaEm;
    }

    private async Task<IReadOnlyList<string>> ConfirmarADoEditalAsync(CenarioDeBancasDaMesmaAnalise cenario)
    {
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        return await cenario.ConfirmarAsync(transacao, cenario.DoEdital);
    }

    private async Task<IReadOnlyList<string>[]> ConfirmarAsDuasAsync(PeriodoDeTrabalhoInformado doEdital, PeriodoDeTrabalhoInformado daCadastrada)
    {
        await using CenarioDeBancasDaMesmaAnalise cenario = await CenarioDeBancasDaMesmaAnalise.CriarAsync(fixture);
        VinculosDaBanca cadastrada = await cenario.CadastrarAsync(daCadastrada);
        await cenario.DarHorarioABancaDoEditalAsync(doEdital);
        await cenario.PorAPessoaEmMontagemAsync(cenario.DoEdital);
        await cenario.PorAPessoaEmMontagemAsync(cadastrada);
        await using TransacaoQueRetemBloqueios primeira = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        await using TransacaoQueRetemBloqueios segunda = await TransacaoQueRetemBloqueios.IniciarAsync(fixture);
        IVerificadorDeAcesso acesso = ApoioDoBloqueioDaBanca.AcessoSincronizado(2);

        return await Task.WhenAll(cenario.ConfirmarAsync(primeira, cenario.DoEdital, acesso), cenario.ConfirmarAsync(segunda, cadastrada, acesso));
    }

    private async Task<int> ComandosDaConfirmacaoAsync(int outrasBancas)
    {
        await using CenarioDeBancasDaMesmaAnalise cenario = await CenarioDeBancasDaMesmaAnalise.CriarAsync(fixture);
        await cenario.DarHorarioABancaDoEditalAsync(Horas(0, 1));
        await cenario.PorAPessoaEmMontagemAsync(cenario.DoEdital);
        for (int i = 1; i <= outrasBancas; i++)
        {
            await cenario.DesignarAPessoaAsync(await cenario.CadastrarAsync(Horas(i, i + 1)));
        }

        ContadorDeComandos contador = new();
        await using TransacaoQueRetemBloqueios transacao = await TransacaoQueRetemBloqueios.IniciarAsync(ContextoComContador(contador));
        (await cenario.ConfirmarAsync(transacao, cenario.DoEdital)).Should().BeEmpty();
        return contador.Comandos;
    }

    private MonolitoDbContext ContextoComContador(ContadorDeComandos contador) =>
        new(new DbContextOptionsBuilder<MonolitoDbContext>().UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention()
            .AddInterceptors(new SoftDeleteInterceptor(TimeProvider.System, userContext: null), new AuditableInterceptor(TimeProvider.System, userContext: null), contador)
            .Options);
}
