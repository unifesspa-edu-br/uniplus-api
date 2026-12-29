namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Monolito.Persistencia;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AtuacoesDaPessoaNasBancasTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    private static readonly DateTimeOffset Inicio = CenarioDeDesignacaoParaAutorizacao.Inicio;

    private static PeriodoDaSubstituicao Periodo => PeriodoDaSubstituicao.Criar(Inicio.AddDays(2), Inicio.AddDays(4));

    [Fact]
    public async Task ObterEmOutrasBancas_TitularEmOutraBanca_DevolveAVigenciaDaDesignacao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca outra = await cenario.DesignarNaEtapaAsync();
        AtuacoesDaPessoaNasBancas leitor = new(cenario.Contexto);

        IReadOnlyList<AtuacaoDaPessoaEmBanca> atuacoes = await leitor.ObterEmOutrasBancasAsync(cenario.ProcessoId, cenario.Banca.BancaId,
            CenarioDeDesignacaoParaAutorizacao.Presidente, Periodo, CancellationToken.None);

        AtuacaoDaPessoaEmBanca atuacao = atuacoes.Should().ContainSingle().Subject;
        atuacao.BancaId.Should().Be(outra.BancaId);
        atuacao.Inicio.Should().Be(Inicio);
        atuacao.Fim.Should().Be(Inicio.AddDays(10));
    }

    [Fact]
    public async Task ObterEmOutrasBancas_SubstituicaoEmOutraBanca_DevolveOPeriodoDaSubstituicao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca etapa = await cenario.BancaDaEtapaAsync();
        await cenario.SubstituirAsync(Inicio);
        AtuacoesDaPessoaNasBancas leitor = new(cenario.Contexto);

        IReadOnlyList<AtuacaoDaPessoaEmBanca> atuacoes = await leitor.ObterEmOutrasBancasAsync(cenario.ProcessoId, etapa.BancaId,
            CenarioDeDesignacaoParaAutorizacao.Vice, Periodo, CancellationToken.None);

        atuacoes.Should().OnlyContain(a => a.BancaId == cenario.Banca.BancaId);
        atuacoes.Select(a => a.Inicio).Should().BeEquivalentTo([Inicio, Inicio.AddDays(2)]);
    }

    [Fact]
    public async Task Consultas_SubstituicaoFuturaCancelada_NaoDevolvemSubstituicao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca etapa = await cenario.BancaDaEtapaAsync();
        await cenario.SubstituirAsync(Inicio, periodoVazio: true, periodo: PeriodoDaSubstituicao.Criar(Inicio.AddDays(3), Inicio.AddDays(4)));
        AtuacoesDaPessoaNasBancas leitor = new(cenario.Contexto);
        IReadOnlyList<AtuacaoDaPessoaEmBanca> atuacoes = await leitor.ObterEmOutrasBancasAsync(cenario.ProcessoId, etapa.BancaId,
            CenarioDeDesignacaoParaAutorizacao.Vice, Periodo, CancellationToken.None);
        IReadOnlyList<AtuacaoDeTitularEmBanca> titulares = await leitor.ObterTitularesEmOutrasBancasAsync(cenario.ProcessoId, etapa.BancaId,
            [CenarioDeDesignacaoParaAutorizacao.Vice], CancellationToken.None);
        AtuacaoDaPessoaEmBanca esperada = new(cenario.Banca.BancaId, Inicio, cenario.VicePresidencia.VigenteAte);
        atuacoes.Should().Equal(esperada);
        titulares.Should().Equal(new AtuacaoDeTitularEmBanca(CenarioDeDesignacaoParaAutorizacao.Vice, esperada));
    }

    [Fact]
    public async Task ObterEmOutrasBancas_PeriodoSemSobreposicao_NaoDevolveAtuacao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        await cenario.DesignarNaEtapaAsync();
        AtuacoesDaPessoaNasBancas leitor = new(cenario.Contexto);

        IReadOnlyList<AtuacaoDaPessoaEmBanca> atuacoes = await leitor.ObterEmOutrasBancasAsync(cenario.ProcessoId, cenario.Banca.BancaId,
            CenarioDeDesignacaoParaAutorizacao.Presidente, PeriodoDaSubstituicao.Criar(Inicio.AddDays(20), Inicio.AddDays(21)), CancellationToken.None);

        atuacoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "Quem é suplente em outra banca não vem como quem atua nela enquanto não substitui")]
    public async Task ObterEmOutrasBancas_SuplenteSemSubstituir_NaoDevolveAtuacao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca outra = await cenario.BancaDaEtapaAsync();
        // O EF não aceita a mesma instância do valor em duas designações rastreadas.
        PessoaDaBanca mesmaPessoa = new(CenarioDeDesignacaoParaAutorizacao.Presidente.Emissor,
            CenarioDeDesignacaoParaAutorizacao.Presidente.ContaId);
        await cenario.DesignarAsync(outra, mesmaPessoa, FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        AtuacoesDaPessoaNasBancas leitor = new(cenario.Contexto);

        IReadOnlyList<AtuacaoDaPessoaEmBanca> atuacoes = await leitor.ObterEmOutrasBancasAsync(cenario.ProcessoId, cenario.Banca.BancaId,
            CenarioDeDesignacaoParaAutorizacao.Presidente, Periodo, CancellationToken.None);

        atuacoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "A banca encerrada não prende o horário de quem atua em outra")]
    public async Task Consultas_OutraBancaEncerrada_NaoDevolvemAtuacao()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca outra = await cenario.DesignarNaEtapaAsync();
        await EncerrarAsync(cenario, outra);
        AtuacoesDaPessoaNasBancas leitor = new(cenario.Contexto);

        IReadOnlyList<AtuacaoDaPessoaEmBanca> atuacoes = await leitor.ObterEmOutrasBancasAsync(cenario.ProcessoId, cenario.Banca.BancaId,
            CenarioDeDesignacaoParaAutorizacao.Presidente, Periodo, CancellationToken.None);
        IReadOnlyList<AtuacaoDeTitularEmBanca> titulares = await leitor.ObterTitularesEmOutrasBancasAsync(cenario.ProcessoId, cenario.Banca.BancaId,
            [CenarioDeDesignacaoParaAutorizacao.Presidente], CancellationToken.None);

        atuacoes.Should().BeEmpty();
        titulares.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarDesignacoesAtuais_BancasPermitidas_DevolveSomenteDesignacoesPermitidas()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca outra = await cenario.DesignarNaEtapaAsync();
        AtuacoesDaPessoaNasBancas leitor = new(cenario.Contexto);

        IReadOnlyList<DesignacaoAtualDaPessoa> lidas = await leitor.ListarDesignacoesAtuaisAsync(cenario.ProcessoId,
            [CenarioDeDesignacaoParaAutorizacao.Presidente], [outra.BancaId], Inicio, CancellationToken.None);

        lidas.Should().ContainSingle().Which.BancaId.Should().Be(outra.BancaId);
    }

    [Fact]
    public async Task ListarDesignacoesAtuais_SemBancas_NaoConsultaOBanco()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        AtuacoesDaPessoaNasBancas leitor = new(cenario.Contexto);
        await cenario.Contexto.DisposeAsync();

        IReadOnlyList<DesignacaoAtualDaPessoa> lidas = await leitor.ListarDesignacoesAtuaisAsync(cenario.ProcessoId,
            [CenarioDeDesignacaoParaAutorizacao.Presidente], [], Inicio, CancellationToken.None);

        lidas.Should().BeEmpty();
    }

    [Fact]
    public async Task ListarDesignacoesAtuais_ParesCruzados_NaoDevolvePessoaNaoSolicitada()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca banca = await cenario.BancaDaEtapaAsync();
        await cenario.IncluirEmMontagemAsync(banca, new PessoaDaBanca("emissor-a", "conta-b"), FuncaoNaBanca.Integrante);
        await cenario.IncluirEmMontagemAsync(banca, new PessoaDaBanca("emissor-a", "conta-a"), FuncaoNaBanca.Integrante);
        AtuacoesDaPessoaNasBancas leitor = new(cenario.Contexto);

        IReadOnlyList<DesignacaoAtualDaPessoa> lidas = await leitor.ListarDesignacoesAtuaisAsync(cenario.ProcessoId,
            [new("emissor-a", "conta-a"), new("emissor-b", "conta-b")], [banca.BancaId], Inicio, CancellationToken.None);

        lidas.Should().ContainSingle().Which.ContaId.Should().Be("conta-a");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task ListarDesignacoesAtuais_ParesCruzadosRegistrados_FiltraNoBanco(int diasDesdeInicio)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca banca = await cenario.BancaDaEtapaAsync();
        await cenario.DesignarAsync(banca, new PessoaDaBanca("emissor-a", "conta-b"), FuncaoNaBanca.Integrante);
        await cenario.DesignarAsync(banca, new PessoaDaBanca("emissor-a", "conta-a"), FuncaoNaBanca.Integrante);
        ConferenciaDoSql conferencia = new();
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString, ServidorDeBancosDeTeste.UsarOHistoricoDoModelo)
            .UseSnakeCaseNamingConvention().AddInterceptors(conferencia).Options;
        await using MonolitoDbContext contexto = new(options);
        IReadOnlyList<DesignacaoAtualDaPessoa> lidas = await new AtuacoesDaPessoaNasBancas(contexto).ListarDesignacoesAtuaisAsync(
            cenario.ProcessoId, [new("emissor-a", "conta-a"), new("emissor-b", "conta-b")], [banca.BancaId],
            Inicio.AddDays(diasDesdeInicio), CancellationToken.None);
        lidas.Should().ContainSingle().Which.ContaId.Should().Be("conta-a");
        conferencia.Consultas.Should().Be(1);
        conferencia.ParesParametrizados.Should().BeTrue();
    }

    private sealed class ConferenciaDoSql : DbCommandInterceptor
    {
        public int Consultas { get; private set; }
        public bool ParesParametrizados { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Consultas++;
            string sql = command.CommandText;
            ParesParametrizados = sql.Contains("pessoa_emissor", StringComparison.Ordinal) && sql.Contains("pessoa_conta_id", StringComparison.Ordinal)
                && sql.Contains(" OR ", StringComparison.Ordinal) && sql.Contains(" AND ", StringComparison.Ordinal)
                && command.Parameters.Count >= 4 && !sql.Contains("emissor-a", StringComparison.Ordinal) && !sql.Contains("conta-a", StringComparison.Ordinal);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }

    private static async Task EncerrarAsync(CenarioDeDesignacaoParaAutorizacao cenario, VinculosDaBanca banca)
    {
        IdentidadeDaBanca identidade = await cenario.Contexto.Set<IdentidadeDaBanca>().SingleAsync(gravada => gravada.Id == banca.BancaId);
        CadastroDaBanca cadastro = CadastroDaBanca.AbrirParaDeclarada(identidade);
        cadastro.Encerrar(new PessoaDaBanca("emissor", "quem-encerrou"), Inicio).IsSuccess.Should().BeTrue();
        cenario.Contexto.Add(cadastro);
        await cenario.Contexto.SaveChangesAsync();
    }
}
