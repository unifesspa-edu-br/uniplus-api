namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoCadastroDasBancas;

/// <summary>O cadastro das bancas gravado no PostgreSQL: o que se lê dele e como duas mudanças simultâneas se enxergam.</summary>
public sealed class CadastroDasBancasPersistenciaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "A banca cadastrada volta com os dados, os períodos e o registro de quem informou cada dado")]
    public async Task Cadastrar_VoltaComOsDados()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo, Periodo(1, 0, 4));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        CadastroDaBanca cadastro = await ObterAsync(contexto, processo, banca);

        (cadastro.Nome, cadastro.Local, cadastro.CadastradaEm, cadastro.EncerradaEm).Should().Be(("Banca A", "Bloco 1", Instante, null));
        cadastro.PeriodosDeTrabalho.Select(static periodo => (periodo.NumeroDaChamada, periodo.IniciaEm, periodo.TerminaEm)).Should().Equal((1, Manha, Manha.AddHours(4)));
        AlteracaoDaBanca[] alteracoes = await contexto.AlteracoesDasBancas.AsNoTracking().Where(alteracao => alteracao.BancaId == banca).ToArrayAsync();
        alteracoes.Select(static alteracao => alteracao.Dado).Should().BeEquivalentTo([DadoDaBanca.Nome, DadoDaBanca.Local, DadoDaBanca.PeriodosDeTrabalho]);
        alteracoes.Should().OnlyContain(static alteracao => alteracao.FeitaPorContaId == Autora.ContaId && alteracao.FeitaEm == Instante);
    }

    [Fact(DisplayName = "O cadastro de um processo não se acha por outro")]
    public async Task Obter_OutroProcesso_NaoAcha()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        (await new CadastroDaBancaRepository(contexto).ObterAsync(Guid.CreateVersion7(), banca, default)).Should().BeNull();
    }

    [Fact(DisplayName = "Quem muda só os períodos avança a versão do cadastro, e a outra mudança simultânea é recusada")]
    public async Task MudarSoOsPeriodos_AvancaAVersao()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo, Periodo(1, 0, 4));
        await using UniPlusDbContext primeiro = fixture.CreateDbContext();
        await using UniPlusDbContext segundo = fixture.CreateDbContext();
        CadastroDaBanca lidoAntes = await ObterAsync(segundo, processo, banca);
        // O período novo coincide em parte com o antigo, que sai na mesma transação.
        (await ObterAsync(primeiro, processo, banca)).Alterar(new("Banca A", "Bloco 1", [Periodo(1, 1, 5)]), Autora, Instante).IsSuccess.Should().BeTrue();
        await primeiro.SaveChangesAsync();
        lidoAntes.Alterar(new("Banca B", "Bloco 1", [Periodo(1, 0, 4)]), Autora, Instante).IsSuccess.Should().BeTrue();

        await segundo.Invoking(static contexto => contexto.SaveChangesAsync()).Should().ThrowAsync<DbUpdateConcurrencyException>();

        await ConferirGravadaAPrimeiraMudancaAsync(processo, banca);
    }

    private async Task ConferirGravadaAPrimeiraMudancaAsync(ProcessoSeletivo processo, Guid banca)
    {
        await using UniPlusDbContext depois = fixture.CreateDbContext();
        CadastroDaBanca cadastro = await ObterAsync(depois, processo, banca);
        cadastro.Nome.Should().Be("Banca A");
        cadastro.PeriodosDeTrabalho.Should().ContainSingle().Which.IniciaEm.Should().Be(Manha.AddHours(1));
    }

    [Fact(DisplayName = "Repetir o cadastro não grava nada")]
    public async Task Alterar_MesmosDados_NaoGrava()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = await CadastrarAsync(fixture, processo, Periodo(1, 0, 4));
        await using UniPlusDbContext contexto = fixture.CreateDbContext();

        (await ObterAsync(contexto, processo, banca)).Alterar(new("Banca A", "Bloco 1", [Periodo(1, 0, 4)]), Autora, Instante.AddHours(1)).IsSuccess.Should().BeTrue();

        (await contexto.SaveChangesAsync()).Should().Be(0);
    }

    [Fact(DisplayName = "A banca do edital ganha cadastro quando a unidade a encerra, mesmo sem nome")]
    public async Task EncerrarDeclarada_GravaSemNome()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        await using (UniPlusDbContext contexto = fixture.CreateDbContext())
        {
            CadastroDaBanca novo = CadastroDaBanca.AbrirParaDeclarada(await contexto.Set<IdentidadeDaBanca>().SingleAsync(identidade => identidade.Id == banca));
            novo.Encerrar(Autora, Instante).IsSuccess.Should().BeTrue();
            new CadastroDaBancaRepository(contexto).Adicionar(novo);
            await contexto.SaveChangesAsync();
        }

        await using UniPlusDbContext depois = fixture.CreateDbContext();
        CadastroDaBanca cadastro = await ObterAsync(depois, processo, banca);
        (cadastro.Nome, cadastro.CadastradaEm, cadastro.EncerradaEm, cadastro.EncerradaPorContaId).Should().Be((null, null, Instante, Autora.ContaId));
    }
}
