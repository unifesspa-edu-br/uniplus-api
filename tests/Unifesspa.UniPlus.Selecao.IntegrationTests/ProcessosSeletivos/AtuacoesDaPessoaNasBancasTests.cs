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

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 0)]
    [InlineData(false, -1)]
    public async Task ListarDesignacoesAtuais_ParesCruzados_FiltraAntesDaMaterializacao(bool montagem, int diasDesdeInicio)
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        VinculosDaBanca banca = await PrepararParesAsync(cenario, montagem);
        ContadorDeLeituras contador = new();
        await using MonolitoDbContext contexto = CriarContexto(contador);
        AtuacoesDaPessoaNasBancas leitor = new(contexto);
        DateTimeOffset instante = Inicio.AddDays(diasDesdeInicio);
        await ConferirParesGravadosAsync(leitor, cenario.ProcessoId, banca.BancaId, instante, contador);
        IReadOnlyList<DesignacaoAtualDaPessoa> lidas = await leitor.ListarDesignacoesAtuaisAsync(
            cenario.ProcessoId, [new("emissor-a", "conta-a"), new("emissor-b", "conta-b")], [banca.BancaId], instante, CancellationToken.None);
        DesignacaoAtualDaPessoa lida = lidas.Should().ContainSingle().Which;
        (lida.Emissor, lida.ContaId).Should().Be(("emissor-a", "conta-a"));
        contador.Leituras.Should().Be(lidas.Count + 1);
    }

    private static async Task<VinculosDaBanca> PrepararParesAsync(CenarioDeDesignacaoParaAutorizacao cenario, bool montagem)
    {
        VinculosDaBanca banca = await cenario.BancaDaEtapaAsync();
        foreach (PessoaDaBanca pessoa in new PessoaDaBanca[] { new("emissor-a", "conta-a"), new("emissor-a", "conta-b") })
        {
            if (montagem)
            {
                await cenario.IncluirEmMontagemAsync(banca, pessoa, FuncaoNaBanca.Integrante);
            }
            else
            {
                await cenario.DesignarAsync(banca, pessoa, FuncaoNaBanca.Integrante);
            }
        }
        return banca;
    }

    private MonolitoDbContext CriarContexto(ContadorDeLeituras contador)
    {
        DbContextOptions<MonolitoDbContext> options = new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString, ServidorDeBancosDeTeste.UsarOHistoricoDoModelo)
            .UseSnakeCaseNamingConvention().AddInterceptors(contador).Options;
        return new MonolitoDbContext(options);
    }

    private static async Task ConferirParesGravadosAsync(
        AtuacoesDaPessoaNasBancas leitor, Guid processoId, Guid bancaId, DateTimeOffset instante, ContadorDeLeituras contador)
    {
        IReadOnlyList<DesignacaoAtualDaPessoa> controle = await leitor.ListarDesignacoesAtuaisAsync(
            processoId, [new("emissor-a", "conta-a"), new("emissor-a", "conta-b")], [bancaId], instante, CancellationToken.None);
        controle.Select(d => (d.Emissor, d.ContaId)).Should().BeEquivalentTo(
            new[] { ("emissor-a", "conta-a"), ("emissor-a", "conta-b") });
        contador.Leituras.Should().Be(controle.Count + 1);
        contador.Reiniciar();
    }

    private sealed class ContadorDeLeituras : DbCommandInterceptor
    {
        public int Leituras { get; private set; }

        public void Reiniciar() => Leituras = 0;

        public override InterceptionResult DataReaderDisposing(DbCommand command, DataReaderDisposingEventData eventData, InterceptionResult result)
        {
            // ReadCount inclui a leitura final que sinaliza o fim do resultado.
            Leituras += eventData.ReadCount;
            return result;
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
