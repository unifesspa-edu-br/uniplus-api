namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ComposicaoDasBancas;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

/// <summary>
/// A contagem de consultas de conta contra o PostgreSQL real: a reserva é uma só instrução e o instante é do banco, então
/// a concorrência, o vencimento do período e a remoção das vencidas só se provam com o banco de verdade.
/// </summary>
public sealed class LimiteDeConsultasDeContaNoPostgresIntegrationTests(ProcessoSeletivoDbFixture banco) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private const int Quantidade = 5;
    private static readonly TimeSpan Duracao = TimeSpan.FromMinutes(30);

    [Fact(DisplayName = "Consultas simultâneas da mesma conta: só as do limite são reservadas")]
    public async Task ReservasSimultaneas_ReservamExatamenteOLimite()
    {
        string conta = NovaConta();

        ResultadoDaReservaDeConsulta[] resultados = await Task.WhenAll(
            Enumerable.Range(0, Quantidade * 4).Select(_ => Reservar(conta)));

        resultados.OfType<ConsultaReservada>().Should().HaveCount(Quantidade);
        resultados.OfType<LimiteDeConsultasExcedido>().Should().HaveCount(Quantidade * 3);
        (await QuantidadeGuardadaAsync(conta)).Should().Be(Quantidade + 1);
    }

    [Fact(DisplayName = "Contas diferentes têm contagens independentes")]
    public async Task ContasDiferentes_NaoSeAfetam()
    {
        string primeira = NovaConta();
        string segunda = NovaConta();
        for (int i = 0; i < Quantidade; i++)
        {
            await Reservar(primeira);
        }

        (await Reservar(primeira)).Should().BeOfType<LimiteDeConsultasExcedido>();
        (await Reservar(segunda)).Should().BeOfType<ConsultaReservada>();
    }

    [Fact(DisplayName = "O excesso informa o que falta para o período vencer, sem passar da duração")]
    public async Task Excesso_InformaOTempoQueFalta()
    {
        string conta = NovaConta();
        for (int i = 0; i < Quantidade; i++)
        {
            await Reservar(conta);
        }

        LimiteDeConsultasExcedido excedido = (await Reservar(conta)).Should().BeOfType<LimiteDeConsultasExcedido>().Subject;

        excedido.TempoRestante.Should().BeGreaterThan(TimeSpan.Zero).And.BeLessThanOrEqualTo(Duracao);
    }

    [Fact(DisplayName = "Período vencido recomeça do zero na consulta seguinte")]
    public async Task PeriodoVencido_RecomecaDoZero()
    {
        string conta = NovaConta();
        for (int i = 0; i <= Quantidade; i++)
        {
            await Reservar(conta);
        }

        await VencerOPeriodoAsync(conta);

        (await Reservar(conta)).Should().BeOfType<ConsultaReservada>();
        (await QuantidadeGuardadaAsync(conta)).Should().Be(1);
    }

    [Fact(DisplayName = "Quantidade aumentada no meio do período só vale no período seguinte")]
    public async Task QuantidadeAumentadaNoMeioDoPeriodo_ValeSoNoPeriodoSeguinte()
    {
        string conta = NovaConta();
        await ReservarVezes(conta, 2, quantidade: 2, Duracao);
        (await Reservar(conta, quantidade: 2, Duracao)).Should().BeOfType<LimiteDeConsultasExcedido>();

        (await Reservar(conta, quantidade: 10, Duracao)).Should().BeOfType<LimiteDeConsultasExcedido>();

        await VencerOPeriodoAsync(conta);
        (await ReservarVezes(conta, 10, quantidade: 10, Duracao)).Should().AllBeOfType<ConsultaReservada>();
        (await Reservar(conta, quantidade: 10, Duracao)).Should().BeOfType<LimiteDeConsultasExcedido>();
    }

    [Fact(DisplayName = "Quantidade reduzida no meio do período só vale no período seguinte")]
    public async Task QuantidadeReduzidaNoMeioDoPeriodo_ValeSoNoPeriodoSeguinte()
    {
        string conta = NovaConta();
        await Reservar(conta, quantidade: 4, Duracao);

        (await ReservarVezes(conta, 3, quantidade: 1, Duracao)).Should().AllBeOfType<ConsultaReservada>();
        (await Reservar(conta, quantidade: 1, Duracao)).Should().BeOfType<LimiteDeConsultasExcedido>();

        await VencerOPeriodoAsync(conta);
        (await Reservar(conta, quantidade: 1, Duracao)).Should().BeOfType<ConsultaReservada>();
        (await Reservar(conta, quantidade: 1, Duracao)).Should().BeOfType<LimiteDeConsultasExcedido>();
    }

    [Fact(DisplayName = "Duração mudada no meio do período não altera o vencimento do período em curso")]
    public async Task DuracaoMudadaNoMeioDoPeriodo_NaoAlteraOVencimento()
    {
        string conta = NovaConta();
        await ReservarVezes(conta, Quantidade, Quantidade, Duracao);

        ResultadoDaReservaDeConsulta resultado = await Reservar(conta, Quantidade, TimeSpan.FromSeconds(30));

        LimiteDeConsultasExcedido excedido = resultado.Should().BeOfType<LimiteDeConsultasExcedido>().Subject;
        excedido.TempoRestante.Should().BeGreaterThan(TimeSpan.FromMinutes(1)).And.BeLessThanOrEqualTo(Duracao);
    }

    [Fact(DisplayName = "A remoção apaga só as contagens vencidas")]
    public async Task Remocao_ApagaSoOsVencidos()
    {
        string vencida = NovaConta();
        string emCurso = NovaConta();
        await Reservar(vencida);
        await Reservar(emCurso);
        await VencerOPeriodoAsync(vencida);

        await using UniPlusDbContext contexto = banco.CreateDbContext();
        int removidas = await Adaptador(contexto).RemoverVencidosAsync(CancellationToken.None);

        removidas.Should().BeGreaterThanOrEqualTo(1);
        (await QuantidadeGuardadaAsync(vencida)).Should().BeNull();
        (await QuantidadeGuardadaAsync(emCurso)).Should().Be(1);
    }

    [Fact(DisplayName = "Remoção e reservas ao mesmo tempo nunca perdem a contagem de um período em curso")]
    public async Task RemocaoEReservasSimultaneas_PreservamAContagemEmCurso()
    {
        string conta = NovaConta();
        await Reservar(conta);

        await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
        {
            await using UniPlusDbContext contexto = banco.CreateDbContext();
            await Adaptador(contexto).RemoverVencidosAsync(CancellationToken.None);
        }).Append(Reservar(conta)));

        (await QuantidadeGuardadaAsync(conta)).Should().Be(2);
    }

    private static string NovaConta() => $"conta-{Guid.NewGuid():N}";

    private LimiteDeConsultasDeContaNoPostgres Adaptador(UniPlusDbContext contexto) => Adaptador(contexto, Quantidade, Duracao);

    private LimiteDeConsultasDeContaNoPostgres Adaptador(UniPlusDbContext contexto, int quantidade, TimeSpan duracao) => new(
        contexto,
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:UniPlusDb"] = banco.ConnectionString }).Build(),
        Options.Create(new LimiteDeConsultasDeContaOptions { Quantidade = quantidade, Duracao = duracao }),
        NullLogger<LimiteDeConsultasDeContaNoPostgres>.Instance);

    private Task<ResultadoDaReservaDeConsulta> Reservar(string conta) => Reservar(conta, Quantidade, Duracao);

    private async Task<ResultadoDaReservaDeConsulta> Reservar(string conta, int quantidade, TimeSpan duracao)
    {
        await using UniPlusDbContext contexto = banco.CreateDbContext();
        return await Adaptador(contexto, quantidade, duracao).ReservarAsync("emissor-de-teste", conta, CancellationToken.None);
    }

    private async Task<IReadOnlyList<ResultadoDaReservaDeConsulta>> ReservarVezes(string conta, int vezes, int quantidade, TimeSpan duracao)
    {
        List<ResultadoDaReservaDeConsulta> resultados = [];
        for (int i = 0; i < vezes; i++)
        {
            resultados.Add(await Reservar(conta, quantidade, duracao));
        }

        return resultados;
    }

    private async Task<int?> QuantidadeGuardadaAsync(string conta)
    {
        await using UniPlusDbContext contexto = banco.CreateDbContext();
        return (await contexto.Database.SqlQuery<int>(
            $"SELECT quantidade AS \"Value\" FROM selecao.limites_de_consulta_de_conta WHERE resumo_da_conta = {LimiteDeConsultasDeContaNoPostgres.ResumoDa("emissor-de-teste", conta)}")
            .ToListAsync()).Select(q => (int?)q).SingleOrDefault();
    }

    private async Task VencerOPeriodoAsync(string conta)
    {
        await using UniPlusDbContext contexto = banco.CreateDbContext();
        await contexto.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE selecao.limites_de_consulta_de_conta SET inicio_do_periodo = now() - interval '2 hours', vence_em = now() - interval '1 hour' WHERE resumo_da_conta = {LimiteDeConsultasDeContaNoPostgres.ResumoDa("emissor-de-teste", conta)}");
    }
}
