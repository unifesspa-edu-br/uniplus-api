namespace Unifesspa.UniPlus.Configuracao.IntegrationTests.LocaisOferta;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Configuracao.Application.Commands.LocaisOferta;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Configuracao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Configuracao.IntegrationTests.Infrastructure;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enderecos;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(ConfiguracaoDbCollection.Name)]
public sealed class LocalOfertaPersistenceTests
{
    private const string AdminA = "admin-a";
    private const string AdminB = "admin-b";

    private static readonly DateTimeOffset Agora = new(2026, 6, 17, 12, 0, 0, TimeSpan.Zero);

    private readonly ConfiguracaoDbFixture _fixture;

    public LocalOfertaPersistenceTests(ConfiguracaoDbFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact(DisplayName = "CA-02: criar LocalOferta persiste tipo, campus responsável e referência de cidade por código")]
    public async Task Insert_PersisteFlatComReferenciaCidade()
    {
        Campus campus = await PersistirCampusAsync();
        LocalOferta local = NovoLocal(TipoLocalOferta.PoloDeEducacaoADistancia, campus.Id, null, "55555");
        await PersistirAsync(local);

        LocalOferta persistido = await LerAsync(local.Id);

        persistido.Tipo.Should().Be(TipoLocalOferta.PoloDeEducacaoADistancia);
        persistido.CampusResponsavelId.Should().Be(campus.Id);
        persistido.CidadeCodigoIbge.Should().Be("1504208");
        persistido.CidadeUf.Should().Be("PA");
        persistido.CidadeOrigem.Should().Be(ReferenciaCidadeGeo.OrigemGeoApi);
        persistido.CreatedBy.Should().Be(AdminA);
    }

    [Fact(DisplayName = "LocalOferta sem campus responsável persiste (FK intra-banco opcional, ADR-0065)")]
    public async Task Insert_SemCampusResponsavel_Persiste()
    {
        LocalOferta local = NovoLocal(TipoLocalOferta.ConvenioDeInteriorizacao, null, null, null);
        await PersistirAsync(local);

        LocalOferta persistido = await LerAsync(local.Id);

        persistido.CampusResponsavelId.Should().BeNull();
    }

    [Fact(DisplayName = "CA-01/CA-07: criar LocalOferta com endereço estruturado preserva o endereço ao gravar e consultar")]
    public async Task Insert_ComEndereco_RoundTrip()
    {
        LocalOferta local = NovoLocal(TipoLocalOferta.PoloDeEducacaoADistancia, null, EnderecoDeMaraba(), null);
        await PersistirAsync(local);

        LocalOferta persistido = await LerAsync(local.Id);

        persistido.Endereco.Should().NotBeNull();
        persistido.Endereco?.Cep.Should().Be("68507590");
        persistido.Endereco?.CidadeCodigoIbge.Should().Be("1504208");
    }

    [Fact(DisplayName = "FK campus_responsavel_id inexistente é rejeitada pelo banco")]
    public async Task Insert_CampusResponsavelInexistente_RejeitadoPelaFk()
    {
        LocalOferta local = LocalOferta.Criar(
            new("CURSO_FORA_DE_SEDE", Guid.CreateVersion7(), "1504208", "Marabá", "PA", null, null),
            Agora).ValorEsperado();

        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        ctx.LocaisOferta.Add(local);

        Func<Task> act = async () => await ctx.SaveChangesAsync();

        await act.Should().ThrowAsync<DbUpdateException>()
            .WithInnerException(typeof(Npgsql.PostgresException));
    }

    [Fact(DisplayName = "CA-05: remover LocalOferta referenciado por oferta de curso viva é bloqueado; oferta removida permite a remoção")]
    public async Task RemoverLocalOferta_ComOfertaCursoViva_Bloqueia()
    {
        LocalOferta local = NovoLocal(TipoLocalOferta.CampusSede, null, null, null);
        OfertaCurso oferta = await PersistirOfertaNoLocalAsync(local);

        await ConferirRemocaoBloqueadaAsync(local.Id);

        await RemoverOfertaAsync(oferta.Id);

        Result liberada = await RemoverLocalAsync(local.Id);

        liberada.IsSuccess.Should().BeTrue("oferta morta não bloqueia — o local fica livre para remoção");
    }

    [Fact(DisplayName = "O tipo é gravado como o código de contrato")]
    public async Task Insert_GravaOCodigoDeContratoDoTipo()
    {
        LocalOferta local = NovoLocal(TipoLocalOferta.PoloDeEducacaoADistancia, null, null, null);
        await PersistirAsync(local);

        await using UniPlusDbContext leitura = _fixture.CreateDbContext(userId: null);
        List<string> gravados = await leitura.Database
            .SqlQuery<string>($"SELECT tipo AS \"Value\" FROM configuracao.locais_de_oferta WHERE id = {local.Id}")
            .ToListAsync();

        gravados.Should().Equal("POLO_DE_EDUCACAO_A_DISTANCIA");
    }

    [Fact(DisplayName = "CHECK de banco rejeita tipo fora do contrato via SQL cru")]
    public async Task Check_RejeitaTipoForaDoContratoViaSqlCru()
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);

        Func<Task> act = async () => await ctx.Database.ExecuteSqlAsync(
            $"INSERT INTO configuracao.locais_de_oferta (id, tipo, cidade_codigo_ibge, cidade_nome, cidade_uf, created_at, is_deleted) VALUES ({Guid.CreateVersion7()}, {"INEXISTENTE"}, {"1504208"}, {"Marabá"}, {"PA"}, {DateTimeOffset.UtcNow}, {false})");

        await act.Should().ThrowAsync<Npgsql.PostgresException>(
            "o CHECK de domínio de tipo impede o INSERT direto");
    }

    private static LocalOferta NovoLocal(
        TipoLocalOferta tipo, Guid? campusResponsavelId, ReferenciaEnderecoGeo? endereco, string? codigoExterno) =>
        LocalOferta.Criar(
            new(tipo.Codigo(), campusResponsavelId, "1504208", "Marabá", "PA", endereco, codigoExterno),
            Agora).ValorEsperado();

    private static ReferenciaEnderecoGeo EnderecoDeMaraba() =>
        ReferenciaEnderecoGeo.Criar(
            new DadosDoEndereco
            {
                Cep = "68507590",
                Logradouro = "Folha 31",
                Numero = "s/n",
                Complemento = null,
                Bairro = "Nova Marabá",
                Distrito = null,
                CidadeCodigoIbge = "1504208",
                CidadeNome = "Marabá",
                CidadeUf = "PA",
                Latitude = -5.3m,
                Longitude = -49.1m,
                NivelResolucao = NivelResolucaoEndereco.Logradouro,
                Origem = "logradouro",
            },
            Agora).ValorEsperado();

    private async Task<Campus> PersistirCampusAsync()
    {
        Campus campus = Campus.Criar(
            "LOFCAM", "Campus Local", "1504208", "Marabá", "PA",
            ReferenciaCidadeGeo.OrigemGeoApi, Agora, null, null).ValorEsperado();
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        ctx.Campi.Add(campus);
        await ctx.SaveChangesAsync();
        return campus;
    }

    private async Task PersistirAsync(LocalOferta local)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        ctx.LocaisOferta.Add(local);
        await ctx.SaveChangesAsync();
    }

    private async Task<LocalOferta> LerAsync(Guid id)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        return await ctx.LocaisOferta.SingleAsync(l => l.Id == id);
    }

    private async Task<bool> ExisteAsync(Guid id)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(userId: null);
        return await ctx.LocaisOferta.AnyAsync(l => l.Id == id);
    }

    private static OfertaCurso NovaOferta(Curso curso, LocalOferta local)
    {
        UnidadeOfertante unidade = UnidadeOfertante.Criar(
            Guid.CreateVersion7(), "FACET", "Faculdade de Computação e Engenharia Elétrica", "Faculdade").ValorEsperado();
        return OfertaCurso.Criar(
            curso.Id, local.Id, unidade,
            new DeclaracaoDaOfertaDeCurso($"OFERTA_{Guid.CreateVersion7():N}".ToUpperInvariant(), "REGULAR", "PRESENCIAL", "EXTENSIVO", "REGULAR", ["MATUTINO"])).ValorEsperado();
    }

    private async Task ConferirRemocaoBloqueadaAsync(Guid localId)
    {
        Result bloqueada = await RemoverLocalAsync(localId);

        bloqueada.IsFailure.Should().BeTrue();
        bloqueada.Error?.Code.Should().Be(LocalOfertaErrorCodes.RemocaoBloqueadaPorOfertaCurso);
        (await ExisteAsync(localId)).Should().BeTrue("o local permanece vivo — a remoção foi bloqueada, não executada");
    }

    private async Task<OfertaCurso> PersistirOfertaNoLocalAsync(LocalOferta local)
    {
        Curso curso = Curso.Criar(
            CodigoUnico(), "Engenharia Civil", "Bacharelado", "Graduação", null).ValorEsperado();
        OfertaCurso oferta = NovaOferta(curso, local);
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        ctx.Cursos.Add(curso);
        ctx.LocaisOferta.Add(local);
        await ctx.SaveChangesAsync();
        ctx.OfertasCurso.Add(oferta);
        await ctx.SaveChangesAsync();
        return oferta;
    }

    private async Task RemoverOfertaAsync(Guid id)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminA);
        OfertaCurso rastreada = await ctx.OfertasCurso.SingleAsync(o => o.Id == id);
        ctx.OfertasCurso.Remove(rastreada);
        await ctx.SaveChangesAsync();
    }

    private async Task<Result> RemoverLocalAsync(Guid id)
    {
        await using UniPlusDbContext ctx = _fixture.CreateDbContext(AdminB);
        return await RemoverLocalOfertaCommandHandler.Handle(
            new RemoverLocalOfertaCommand(id), new LocalOfertaRepository(ctx), ctx, CancellationToken.None);
    }

    private static string CodigoUnico() => $"CUR_{Guid.NewGuid().ToString("N")[..12].ToUpperInvariant()}";
}
