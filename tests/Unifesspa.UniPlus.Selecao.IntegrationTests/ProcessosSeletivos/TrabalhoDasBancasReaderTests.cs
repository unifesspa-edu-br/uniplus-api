namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoCadastroDasBancas;

/// <summary>A leitura dos períodos de trabalho e da duração da entrevista, que a agenda das entrevistas usa.</summary>
public sealed class TrabalhoDasBancasReaderTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "Traz a última duração e os períodos da chamada pedida, em ordem, com uma entrada por banca")]
    public async Task Obter_ChamadaPedida_TrazPeriodosEmOrdem()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid declarada = CenarioDeDesignacaoEmBanca.Banca(processo);
        Guid comPeriodos = await CadastrarAsync(fixture, processo, Periodo(1, 6, 8), Periodo(1, 0, 4), Periodo(2, 24, 28));
        Guid semPeriodos = await CadastrarAsync(fixture, processo);
        await DefinirParametrosAsync(fixture, processo, 20, 30);

        TrabalhoDasBancas trabalho = await LerAsync(new(processo.Id, declarada, 1, [declarada, comPeriodos, semPeriodos, comPeriodos]));

        trabalho.DuracaoDaEntrevista.Should().Be(TimeSpan.FromMinutes(30));
        trabalho.PeriodosPorBanca.Keys.Should().BeEquivalentTo([declarada, comPeriodos, semPeriodos]);
        trabalho.PeriodosPorBanca[comPeriodos].Should().Equal(
            new PeriodoDeTrabalho(Manha, Manha.AddHours(4)), new PeriodoDeTrabalho(Manha.AddHours(6), Manha.AddHours(8)));
        trabalho.PeriodosPorBanca[declarada].Should().BeEmpty();
        trabalho.PeriodosPorBanca[semPeriodos].Should().BeEmpty();
    }

    [Fact(DisplayName = "Em fase sem chamadas só vêm os períodos sem número de chamada")]
    public async Task Obter_SemChamada_TrazSoOsPeriodosSemNumero()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid semNumero = await CadastrarAsync(fixture, processo, Periodo(null, 0, 4));
        Guid comNumero = await CadastrarAsync(fixture, processo, Periodo(1, 6, 8));

        TrabalhoDasBancas trabalho = await LerAsync(new(processo.Id, CenarioDeDesignacaoEmBanca.Banca(processo), null, [semNumero, comNumero]));

        trabalho.DuracaoDaEntrevista.Should().BeNull();
        trabalho.PeriodosPorBanca[semNumero].Should().Equal(new PeriodoDeTrabalho(Manha, Manha.AddHours(4)));
        trabalho.PeriodosPorBanca[comNumero].Should().BeEmpty();
    }

    [Fact(DisplayName = "Os dados de um processo não aparecem na leitura de outro")]
    public async Task Obter_OutroProcesso_NaoTrazNada()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo, Periodo(1, 0, 4));
        await DefinirParametrosAsync(fixture, processo, 20);

        TrabalhoDasBancas trabalho = await LerAsync(new(Guid.CreateVersion7(), CenarioDeDesignacaoEmBanca.Banca(processo), 1, [banca]));

        trabalho.DuracaoDaEntrevista.Should().BeNull();
        trabalho.PeriodosPorBanca[banca].Should().BeEmpty();
    }

    // Toda leitura destes testes consulta o banco duas vezes, sem rastrear nada, qualquer que seja a quantidade de bancas.
    private async Task<TrabalhoDasBancas> LerAsync(PedidoDoTrabalhoDasBancas pedido)
    {
        ContagemDeConsultas contagem = new();
        await using MonolitoDbContext contexto = new(new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention().AddInterceptors(contagem).Options);

        TrabalhoDasBancas trabalho = await new TrabalhoDasBancasReader(contexto).ObterAsync(pedido, default);

        contagem.Consultas.Should().Be(2);
        contexto.ChangeTracker.Entries().Should().BeEmpty();
        return trabalho;
    }

    private sealed class ContagemDeConsultas : DbCommandInterceptor
    {
        internal int Consultas { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Consultas++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
