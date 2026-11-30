namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.DadosCandidato;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Readers;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.DadosCandidato.DadoCandidatoCodigoDeTeste;

/// <summary>
/// A gravação do dado no banco: concorrência otimista da edição e dos valores, gravação sem mudança
/// e autoria de quem cria e de quem altera.
/// </summary>
[Collection(ConfiguracaoDbCollection.Name)]
public sealed class DadoCandidatoGravacaoTests
{
    private readonly ConfiguracaoDbFixture _fixture;

    public DadoCandidatoGravacaoTests(ConfiguracaoDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "Duas edições concorrentes do mesmo dado: a segunda é recusada pela concorrência otimista")]
    public async Task EdicaoConcorrente_SegundaRecusada()
    {
        DadoCandidato dado = NovoDadoDoAdministrador();
        try
        {
            await GravarDadoAsync(dado);
            await EdicaoConcorrenteNoBancoAsync(dado.Id);
        }
        finally
        {
            await RemoverAsync(dado.Id);
        }
    }

    [Fact(DisplayName = "Correção e reordenação concorrentes dos valores do mesmo dado: a segunda é recusada pela concorrência otimista")]
    public async Task CorrecaoEReordenacaoConcorrentesDosValores_SegundaRecusada()
    {
        DadoCandidato dado = NovoDadoCategoricoComDoisValores();
        try
        {
            await GravarDadoAsync(dado);
            await CorrecaoEReordenacaoConcorrentesDosValoresNoBancoAsync(dado.Id);
        }
        finally
        {
            await RemoverAsync(dado.Id);
        }
    }

    [Fact(DisplayName = "Acréscimo e reordenação concorrentes dos valores: a segunda gravação é recusada pela concorrência otimista")]
    public async Task AcrescimoEReordenacaoConcorrentes_SegundaRecusada()
    {
        DadoCandidato dado = NovoDadoCategoricoComDoisValores();
        try
        {
            await GravarDadoAsync(dado);
            await AcrescimoEReordenacaoConcorrentesNoBancoAsync(dado.Id);
        }
        finally
        {
            await RemoverAsync(dado.Id);
        }
    }

    [Fact(DisplayName = "Correção com os mesmos textos e reordenação na ordem atual não gravam nada no dado")]
    public async Task CorrecaoEReordenacaoSemMudanca_NaoAvancamAVersaoNemOCarimbo()
    {
        DadoCandidato dado = NovoDadoCategoricoComDoisValores();
        try
        {
            await GravarDadoAsync(dado);
            await CorrecaoEReordenacaoSemMudancaNoBancoAsync(dado.Id);
        }
        finally
        {
            await RemoverAsync(dado.Id);
        }
    }

    [Fact(DisplayName = "Cadastro e edição do dado registram quem criou e quem alterou")]
    public async Task CadastroEEdicao_RegistramAutoria()
    {
        DadoCandidato dado = NovoDadoDoAdministrador();
        try
        {
            await GravarDadoAsync(dado);
            await CadastroEEdicaoNoBancoAsync(dado.Id);
        }
        finally
        {
            await RemoverAsync(dado.Id);
        }
    }

    private async Task GravarDadoAsync(DadoCandidato dado)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: "admin-1");
        ctx.DadosCandidato.Add(dado);
        await ctx.SaveChangesAsync();
    }

    private async Task EdicaoConcorrenteNoBancoAsync(Guid id)
    {
        await using UniPlusDbContext primeiro = _fixture.CreateDbContext(userId: "admin-1");
        await using UniPlusDbContext segundo = _fixture.CreateDbContext(userId: "admin-2");
        DadoCandidato noPrimeiro = await primeiro.DadosCandidato.SingleAsync(f => f.Id == id);
        DadoCandidato noSegundo = await segundo.DadosCandidato.SingleAsync(f => f.Id == id);

        noPrimeiro.AlterarDescritivo("Nome da primeira edição", "Descrição do dado.", null).IsSuccess.Should().BeTrue();
        await primeiro.SaveChangesAsync();
        noSegundo.AlterarDescritivo("Nome da segunda edição", "Descrição do dado.", null).IsSuccess.Should().BeTrue();

        Func<Task> act = () => segundo.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    private async Task CorrecaoEReordenacaoConcorrentesDosValoresNoBancoAsync(Guid id)
    {
        await using UniPlusDbContext primeiro = _fixture.CreateDbContext(userId: "admin-1");
        await using UniPlusDbContext segundo = _fixture.CreateDbContext(userId: "admin-2");
        DadoCandidatoRepository repositorioDoPrimeiro = new(primeiro);
        DadoCandidatoRepository repositorioDoSegundo = new(segundo);
        DadoCandidato noPrimeiro = (await repositorioDoPrimeiro.ObterPorIdAsync(id, CancellationToken.None))!;
        DadoCandidato noSegundo = (await repositorioDoSegundo.ObterPorIdAsync(id, CancellationToken.None))!;

        noPrimeiro.CorrigirValor("A", "A corrigido", null).IsSuccess.Should().BeTrue();
        await primeiro.SaveChangesAsync();
        noSegundo.ReordenarValores(["B", "A"]).IsSuccess.Should().BeTrue();

        Func<Task> act = () => segundo.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    private async Task AcrescimoEReordenacaoConcorrentesNoBancoAsync(Guid id)
    {
        await using UniPlusDbContext primeiro = _fixture.CreateDbContext(userId: "admin-1");
        await using UniPlusDbContext segundo = _fixture.CreateDbContext(userId: "admin-2");
        DadoCandidato noPrimeiro = (await new DadoCandidatoRepository(primeiro).ObterPorIdAsync(id, CancellationToken.None))!;
        DadoCandidato noSegundo = (await new DadoCandidatoRepository(segundo).ObterPorIdAsync(id, CancellationToken.None))!;

        noPrimeiro.AdicionarValorDominio("C", "C", 2, ativo: true).IsSuccess.Should().BeTrue();
        await primeiro.SaveChangesAsync();
        noSegundo.ReordenarValores(["B", "A"]).IsSuccess.Should().BeTrue();

        Func<Task> act = () => segundo.SaveChangesAsync();
        await act.Should().ThrowAsync<DbUpdateConcurrencyException>();
    }

    private async Task CorrecaoEReordenacaoSemMudancaNoBancoAsync(Guid id)
    {
        await using UniPlusDbContext ctx2 = _fixture.CreateDbContext(userId: "admin-2");
        DadoCandidato rastreado = (await new DadoCandidatoRepository(ctx2).ObterPorIdAsync(id, CancellationToken.None))!;
        DateTimeOffset? carimboAntes = rastreado.UpdatedAt;
        string? autorAntes = rastreado.UpdatedBy;

        rastreado.CorrigirValor("A", "A", null).IsSuccess.Should().BeTrue();
        rastreado.ReordenarValores(["A", "B"]).IsSuccess.Should().BeTrue();
        ctx2.ChangeTracker.HasChanges().Should().BeFalse();
        await ctx2.SaveChangesAsync();

        await using UniPlusDbContext leitura = _fixture.CreateDbContext(userId: null);
        DadoCandidato persistido = await leitura.DadosCandidato.AsNoTracking().SingleAsync(f => f.Id == id);
        persistido.UpdatedAt.Should().Be(carimboAntes);
        persistido.UpdatedBy.Should().Be(autorAntes);
    }

    private async Task CadastroEEdicaoNoBancoAsync(Guid id)
    {
        await using (UniPlusDbContext ctx = _fixture.CreateDbContext(userId: "admin-2"))
        {
            DadoCandidato rastreado = await ctx.DadosCandidato.SingleAsync(f => f.Id == id);
            rastreado.Desativar().IsSuccess.Should().BeTrue();
            await ctx.SaveChangesAsync();
        }

        await using UniPlusDbContext leitura = _fixture.CreateDbContext(userId: null);
        DadoCandidato persistido = await leitura.DadosCandidato.AsNoTracking().SingleAsync(f => f.Id == id);
        persistido.CreatedBy.Should().Be("admin-1");
        persistido.UpdatedBy.Should().Be("admin-2");
    }

    private static DadoCandidato NovoDadoCategoricoComDoisValores()
    {
        string codigo = CodigoUnico();
        DadoCandidato dado = CriacaoDoDado.Criar(
            new DescritivoDoDado(codigo, "Dado com valores", "Descrição do dado."),
            OrigemDado.Declarado,
            $"CAMPO_FORMULARIO:{codigo}",
            new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.ValorUnico, FonteValoresDado.Catalogo, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, "Teste", HipoteseLegalTratamento.CumprimentoObrigacaoLegal),
            sistema: false).Value!;
        dado.AdicionarValorDominio("A", "A", 0, ativo: true).IsSuccess.Should().BeTrue();
        dado.AdicionarValorDominio("B", "B", 1, ativo: true).IsSuccess.Should().BeTrue();
        return dado;
    }

    /// <summary>O banco é compartilhado pela coleção: o dado criado pelo teste sai no fim, para não mudar o seed que os outros contam.</summary>
    private async Task RemoverAsync(Guid id)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        await ctx.DadosCandidato.Where(f => f.Id == id).ExecuteDeleteAsync();
    }

    private static DadoCandidato NovoDadoDoAdministrador()
    {
        string codigo = CodigoUnico();
        return CriacaoDoDado.Criar(
            new DescritivoDoDado(codigo, "Dado do administrador", "Descrição do dado."),
            OrigemDado.Declarado,
            $"CAMPO_FORMULARIO:{codigo}",
            new DefinicaoDoDado(TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, null, null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Pessoal, "Teste", HipoteseLegalTratamento.CumprimentoObrigacaoLegal),
            sistema: false).Value!;
    }
}
