namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>Cadastra, muda e encerra bancas ao lado da banca da fase de um processo já semeado.</summary>
internal static class ApoioDoCadastroDasBancas
{
    internal static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade", "Fernanda Drumond");

    internal static readonly DateTimeOffset Instante = new(2027, 1, 20, 12, 30, 0, TimeSpan.Zero);

    internal static readonly DateTimeOffset Manha = new(2027, 1, 29, 11, 0, 0, TimeSpan.Zero);

    internal static PeriodoDeTrabalhoInformado Periodo(int? chamada, int horaInicial, int horaFinal) =>
        new(chamada, Manha.AddHours(horaInicial), Manha.AddHours(horaFinal));

    internal static async Task<Guid> CadastrarAsync(
        ProcessoSeletivoDbFixture fixture, ProcessoSeletivo processo, params PeriodoDeTrabalhoInformado[] periodos)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await CadastrarAoLadoAsync(contexto, CenarioDeDesignacaoEmBanca.Banca(processo), periodos);
    }

    internal static async Task<Guid> CadastrarAoLadoAsync(
        UniPlusDbContext contexto, Guid origem, params PeriodoDeTrabalhoInformado[] periodos)
    {
        IdentidadeDaBanca banca = IdentidadeDaBanca.CadastrarAoLadoDe(
            await contexto.Set<IdentidadeDaBanca>().AsNoTracking().SingleAsync(identidade => identidade.Id == origem));
        new CadastroDaBancaRepository(contexto).Adicionar(
            banca, CadastroDaBanca.Cadastrar(banca, Dados(periodos), Autora, Instante).Value!);
        await contexto.SaveChangesAsync();
        return banca.Id;
    }

    // O período sem número só existe em fase sem chamadas.
    private static DadosDoCadastroDaBanca Dados(PeriodoDeTrabalhoInformado[] periodos) => new("Banca A", "Bloco 1", periodos)
    {
        FaseOrganizadaEmChamadas = periodos.All(static periodo => periodo.NumeroDaChamada is not null),
    };

    internal static async Task<CadastroDaBanca> ObterAsync(UniPlusDbContext contexto, ProcessoSeletivo processo, Guid banca) =>
        (await new CadastroDaBancaRepository(contexto).ObterAsync(processo.Id, banca, default))!;

    internal static async Task EncerrarAsync(ProcessoSeletivoDbFixture fixture, ProcessoSeletivo processo, Guid banca)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        (await ObterAsync(contexto, processo, banca)).Encerrar(Autora, Instante).IsSuccess.Should().BeTrue();
        await contexto.SaveChangesAsync();
    }

    internal static async Task DefinirParametrosAsync(ProcessoSeletivoDbFixture fixture, ProcessoSeletivo processo, params int[] duracoes)
    {
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        foreach (int duracao in duracoes)
        {
            await using UniPlusDbContext contexto = fixture.CreateDbContext();
            ParametrosDaEntrevistaRepository repositorio = new(contexto);
            DefinicaoDosParametrosDaEntrevista? ultima = await repositorio.ObterUltimaAsync(processo.Id, banca, default);
            repositorio.Adicionar(DefinicaoDosParametrosDaEntrevista.Registrar(
                processo.Id, banca, ultima, ParametrosDaEntrevista.Conferir(duracao, null, null, null, null).Value!, Autora, Instante));
            await contexto.SaveChangesAsync();
        }
    }

    /// <summary>Executa a instrução sem passar pelo domínio e devolve a recusa do banco.</summary>
    internal static async Task<PostgresException> RecusaAsync(ProcessoSeletivoDbFixture fixture, FormattableString instrucao)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Func<Task> executar = () => contexto.Database.ExecuteSqlInterpolatedAsync(instrucao);

        return (await executar.Should().ThrowAsync<PostgresException>()).Which;
    }
}
