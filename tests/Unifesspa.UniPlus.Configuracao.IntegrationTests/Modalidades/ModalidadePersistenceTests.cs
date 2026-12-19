namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.Modalidades;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;

using static Unifesspa.UniPlus.Configuracao.IntegrationTests.Modalidades.ApoioDaPersistenciaDeModalidades;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class ModalidadePersistenceTests(ConfiguracaoDbFixture fixture)
{
    private readonly ConfiguracaoDbFixture _fixture = fixture;

    [Fact(DisplayName = "Índice de código rejeita duplicata ativa e aceita modalidade removida")]
    public async Task UniquePartial_Codigo_RejeitaDuplicataAtiva()
    {
        await using UniPlusDbContext context = _fixture.CreateDbContext(AdminA);
        await using IDbContextTransaction transacao = await context.Database.BeginTransactionAsync();
        string codigo = CodigoUnico();
        await context.Database.ExecuteSqlAsync($"INSERT INTO configuracao.modalidades (id, codigo, nome, natureza_legal, composicao_vagas, regra_de_aplicabilidade, created_at, is_deleted) VALUES ({Guid.CreateVersion7()}, {codigo}, {NomeDe(codigo)}, {"AMPLA"}, {"RESTANTE_DAS_VAGAS_OFERTADAS"}, '[]'::jsonb, {DateTimeOffset.UtcNow}, {false}), ({Guid.CreateVersion7()}, {codigo}, {NomeDe(codigo) + " removida"}, {"AMPLA"}, {"RESTANTE_DAS_VAGAS_OFERTADAS"}, '[]'::jsonb, {DateTimeOffset.UtcNow}, {true})");
        Func<Task> gravar = async () => await context.Database.ExecuteSqlAsync($"INSERT INTO configuracao.modalidades (id, codigo, nome, natureza_legal, composicao_vagas, regra_de_aplicabilidade, created_at, is_deleted) VALUES ({Guid.CreateVersion7()}, {codigo}, {NomeDe(codigo) + " duplicada"}, {"AMPLA"}, {"RESTANTE_DAS_VAGAS_OFERTADAS"}, '[]'::jsonb, {DateTimeOffset.UtcNow}, {false})");
        Npgsql.PostgresException erro = (await gravar.Should().ThrowAsync<Npgsql.PostgresException>()).Which;
        erro.SqlState.Should().Be("23505");
        erro.ConstraintName.Should().Be(RestricoesDoBanco.ModalidadeCodigoAtivos);
    }

    [Theory(DisplayName = "As colunas gravam os códigos de contrato das modalidades semeadas")]
    [InlineData("AC", "AMPLA|RESTANTE_DAS_VAGAS_OFERTADAS|<null>")]
    [InlineData("LB_PPI", "COTA_RESERVADA|DENTRO_DA_RESERVA_LEGAL|SEGUE_ORDEM_DE_REMANEJAMENTO")]
    [InlineData("AC_PCD", "ACAO_AFIRMATIVA|RETIRADA_DE_OUTRA_MODALIDADE|DESTINO_UNICO")]
    public async Task Colunas_ModalidadeSemeada_GravamCodigosDeContrato(string codigo, string esperado)
    {
        await using UniPlusDbContext context = _fixture.CreateDbContext(userId: null);
        List<string> gravados = await context.Database.SqlQuery<string>($"""
            SELECT natureza_legal || '|' || composicao_vagas || '|' || coalesce(regra_remanejamento, '<null>') AS "Value"
            FROM configuracao.modalidades WHERE codigo = {codigo} AND NOT is_deleted
            """).ToListAsync();
        gravados.Should().Equal(esperado);
    }

    [Fact(DisplayName = "Alteração dos campos editáveis é gravada")]
    public async Task Atualizar_ModalidadeEntregue_PersisteOsCampos()
    {
        await using UniPlusDbContext context = _fixture.CreateDbContext(AdminA);
        await using IDbContextTransaction transacao = await context.Database.BeginTransactionAsync();
        Modalidade modalidade = await context.Modalidades.SingleAsync(m => m.Codigo == CodigoModalidade.Criar("AC_PCD").Value!);
        modalidade.Atualizar(new DeclaracaoDaModalidade("Nome corrigido", "Descrição corrigida", "Base legal corrigida")).IsSuccess.Should().BeTrue();
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        Modalidade gravada = await context.Modalidades.SingleAsync(m => m.Id == modalidade.Id);
        gravada.Nome.Should().Be("Nome corrigido");
        gravada.Descricao.Should().Be("Descrição corrigida");
        gravada.BaseLegal.Should().Be("Base legal corrigida");
    }

    [Fact(DisplayName = "Índice único rejeita nome de outra modalidade ativa")]
    public async Task Atualizar_NomeRepetido_IndiceDoBancoRecusa()
    {
        await using UniPlusDbContext context = _fixture.CreateDbContext(AdminA);
        await using IDbContextTransaction transacao = await context.Database.BeginTransactionAsync();
        List<Modalidade> modalidades = await context.Modalidades.OrderBy(m => m.Nome).Take(2).ToListAsync();
        modalidades[1].Atualizar(new DeclaracaoDaModalidade(modalidades[0].Nome, null, null)).IsSuccess.Should().BeTrue();
        Func<Task> gravar = async () => await context.SaveChangesAsync();
        DbUpdateException erro = (await gravar.Should().ThrowAsync<DbUpdateException>()).Which;
        Npgsql.PostgresException pg = erro.InnerException.Should().BeOfType<Npgsql.PostgresException>().Which;
        pg.SqlState.Should().Be("23505");
        pg.ConstraintName.Should().Be(RestricoesDoBanco.ModalidadeNomeAtivos);
    }

    [Fact(DisplayName = "O repositório encontra o nome e exclui a própria modalidade")]
    public async Task Repositorio_NomeExisteEntreVivos_ExcluiAPropria()
    {
        await using UniPlusDbContext context = _fixture.CreateDbContext(userId: null);
        await using IDbContextTransaction transacao = await context.Database.BeginTransactionAsync();
        Modalidade modalidade = await context.Modalidades.OrderBy(m => m.Nome).FirstAsync();
        string nome = $"Nome de teste {Guid.NewGuid():N}";
        modalidade.Atualizar(new DeclaracaoDaModalidade(nome, modalidade.Descricao, modalidade.BaseLegal)).IsSuccess.Should().BeTrue();
        await context.SaveChangesAsync();
        ModalidadeRepository repositorio = new(context);
        (await repositorio.NomeExisteEntreVivosAsync(modalidade.Nome, null, default)).Should().BeTrue();
        (await repositorio.NomeExisteEntreVivosAsync($"  {modalidade.Nome}  ", null, default)).Should().BeTrue();
        (await repositorio.NomeExisteEntreVivosAsync(modalidade.Nome, modalidade.Id, default)).Should().BeFalse();
        (await repositorio.NomeExisteEntreVivosAsync(nome.ToUpperInvariant(), null, default)).Should().BeFalse("a comparação é exata");
    }

    [Fact(DisplayName = "CHECK de banco rejeita natureza fora do domínio via SQL cru")]
    public async Task Check_RejeitaNaturezaForaDoDominioViaSqlCru()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        Func<Task> act = async () => await ctx.Database.ExecuteSqlAsync(
            $"INSERT INTO configuracao.modalidades (id, codigo, nome, natureza_legal, composicao_vagas, regra_de_aplicabilidade, created_at, is_deleted) VALUES ({Guid.CreateVersion7()}, {CodigoUnico()}, {"Nome de teste"}, {"INVALIDA"}, {"RESTANTE_DAS_VAGAS_OFERTADAS"}, '[]'::jsonb, {DateTimeOffset.UtcNow}, {false})");

        Npgsql.PostgresException erro = (await act.Should().ThrowAsync<Npgsql.PostgresException>(
            "o CHECK de domínio de natureza_legal impede o INSERT direto")).Which;
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_modalidades_natureza_legal");
    }

    [Fact(DisplayName = "CHECK de banco rejeita código fora do formato via SQL cru")]
    public async Task Check_RejeitaCodigoForaDoFormatoViaSqlCru()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        Func<Task> act = async () => await ctx.Database.ExecuteSqlAsync(
            $"INSERT INTO configuracao.modalidades (id, codigo, nome, natureza_legal, composicao_vagas, regra_de_aplicabilidade, created_at, is_deleted) VALUES ({Guid.CreateVersion7()}, {"lb-ppi"}, {"Nome de teste"}, {"AMPLA"}, {"RESTANTE_DAS_VAGAS_OFERTADAS"}, '[]'::jsonb, {DateTimeOffset.UtcNow}, {false})");

        Npgsql.PostgresException erro = (await act.Should().ThrowAsync<Npgsql.PostgresException>(
            "o CHECK codigo ~ '^[A-Z0-9_]+$' impede o INSERT direto")).Which;
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_modalidades_codigo_formato");
    }

    [Fact(DisplayName = "CHECK de banco rejeita RETIRADA_DE_OUTRA_MODALIDADE sem origem via SQL cru")]
    public async Task Check_RejeitaRetiradaDeOutraModalidadeSemOrigemViaSqlCru()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        Func<Task> act = async () => await ctx.Database.ExecuteSqlAsync(
            $"INSERT INTO configuracao.modalidades (id, codigo, nome, natureza_legal, composicao_vagas, regra_de_aplicabilidade, created_at, is_deleted) VALUES ({Guid.CreateVersion7()}, {CodigoUnico()}, {"Nome de teste"}, {"AMPLA"}, {"RETIRADA_DE_OUTRA_MODALIDADE"}, '[]'::jsonb, {DateTimeOffset.UtcNow}, {false})");

        Npgsql.PostgresException erro = (await act.Should().ThrowAsync<Npgsql.PostgresException>(
            "o CHECK (composicao_vagas = 'RETIRADA_DE_OUTRA_MODALIDADE') = (composicao_origem IS NOT NULL) impede o INSERT direto")).Which;
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_modalidades_retirada_de_outra_modalidade_origem");
    }

    [Fact(DisplayName = "CHECK de banco rejeita origem preenchida sem RETIRADA_DE_OUTRA_MODALIDADE via SQL cru")]
    public async Task Check_RejeitaOrigemSemRetiradaDeOutraModalidadeViaSqlCru()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        Func<Task> act = async () => await ctx.Database.ExecuteSqlAsync(
            $"INSERT INTO configuracao.modalidades (id, codigo, nome, natureza_legal, composicao_vagas, composicao_origem, regra_de_aplicabilidade, created_at, is_deleted) VALUES ({Guid.CreateVersion7()}, {CodigoUnico()}, {"Nome de teste"}, {"AMPLA"}, {"RESTANTE_DAS_VAGAS_OFERTADAS"}, {"AC"}, '[]'::jsonb, {DateTimeOffset.UtcNow}, {false})");

        Npgsql.PostgresException erro = (await act.Should().ThrowAsync<Npgsql.PostgresException>(
            "o CHECK de coerência RETIRADA_DE_OUTRA_MODALIDADE⟺origem impede o INSERT direto")).Which;
        erro.SqlState.Should().Be("23514");
        erro.ConstraintName.Should().Be("ck_modalidades_retirada_de_outra_modalidade_origem");
    }

}
