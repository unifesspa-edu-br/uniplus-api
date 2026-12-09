namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Data.Common;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class ConsultasDoDonoTests(InscricaoDbFixture fixture)
{
    [Fact]
    public async Task ObterDonoDaAtiva_InscricaoExistente_ProjetaSemDecifrar()
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await new CenarioDaInscricaoGravada(fixture).GravarAsync(inscricao);
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        GuardaDeConsulta guarda = new("SELECT");
        await using MonolitoDbContext contexto = Contexto(guarda);
        DonoDaInscricao? dono = await RepositoriosDaInscricaoDeTeste.Consultas(contexto, fixture, cifra)
            .ObterDonoDaAtivaPorProcessoECpfAsync(inscricao.ProcessoSeletivoId, inscricao.Titular.Cpf);
        dono.Should().Be(new DonoDaInscricao(inscricao.Id, inscricao.Titular.ContaId));
        guarda.Consultas.Should().Be(1);
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
    }

    [Fact]
    public async Task ObterDonoDaUltima_InscricaoExistente_ProjetaSemDecifrar()
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, Guid.CreateVersion7());
        await new CenarioDaInscricaoGravada(fixture).GravarAsync(inscricao);
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        GuardaDeConsulta guarda = new("SELECT");
        await using MonolitoDbContext contexto = Contexto(guarda);
        DonoDaInscricao? dono = await RepositoriosDaInscricaoDeTeste.Consultas(contexto, fixture, cifra)
            .ObterDonoDaUltimaPorProcessoECpfAsync(inscricao.ProcessoSeletivoId, inscricao.Titular.Cpf);
        dono.Should().Be(new DonoDaInscricao(inscricao.Id, inscricao.Titular.ContaId));
        guarda.Consultas.Should().Be(1);
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
    }

    [Fact]
    public async Task ObterDonoDaUltima_CancelamentosNoMesmoInstante_DesempataPeloId()
    {
        Guid processo = Guid.CreateVersion7();
        DateTimeOffset instante = DateTimeOffset.UtcNow;
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao primeira = await GravarCanceladaAsync(cenario, processo, instante, "001101");
        Inscricao segunda = await GravarCanceladaAsync(cenario, processo, instante, "001102");
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        DonoDaInscricao? dono = await cenario.Consultas(contexto)
            .ObterDonoDaUltimaPorProcessoECpfAsync(processo, primeira.Titular.Cpf);
        dono!.InscricaoId.Should().Be(new[] { primeira.Id, segunda.Id }.Max());
    }

    private static async Task<Inscricao> GravarCanceladaAsync(CenarioDaInscricaoGravada cenario,
        Guid processo, DateTimeOffset instante, string numero)
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.FernandaDrumond, processo);
        CenarioDaInscricaoGravada.Enviar(inscricao, numero).IsSuccess.Should().BeTrue();
        await cenario.GravarAsync(inscricao);
        await cenario.CancelarAsync(inscricao.Id, null, instante);
        return inscricao;
    }

    [Fact]
    public async Task ObterTodasPorCpfEConta_ContaDivergente_NaoDecifraEDonoRecebeInscricao()
    {
        Inscricao inscricao = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.KevinCarvalho, Guid.CreateVersion7());
        CenarioDaInscricaoGravada cenario = new(fixture);
        await cenario.GravarAsync(inscricao);
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        IReadOnlyList<InscricaoNaListaDoDono> negadas = await RepositoriosDaInscricaoDeTeste.Consultas(contexto, fixture, cifra).ObterTodasPorCpfEContaAsync(inscricao.Titular.Cpf, "outra-conta");
        negadas.Should().NotContain(i => i.Id == inscricao.Id);
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
        (await cenario.Consultas(contexto).ObterTodasPorCpfEContaAsync(inscricao.Titular.Cpf, inscricao.Titular.ContaId)).Should().Contain(i => i.Id == inscricao.Id);
    }

    [Fact]
    public async Task ObterTodasPorCpfEConta_MesmoCpfEmContasDiferentes_SeparaInscricoes()
    {
        Inscricao primeira = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.KevinCarvalho, Guid.CreateVersion7(), "conta-1");
        Inscricao segunda = CenarioDaInscricaoGravada.NovaInscricao(PersonasDeTeste.KevinCarvalho, Guid.CreateVersion7(), "conta-2");
        CenarioDaInscricaoGravada cenario = new(fixture);
        await cenario.GravarAsync(primeira);
        await cenario.GravarAsync(segunda);
        await using UniPlusDbContext contexto = cenario.CriarDbContext();
        ConsultasDaInscricaoDoDono repo = cenario.Consultas(contexto);
        IReadOnlyList<InscricaoNaListaDoDono> conta1 = await repo.ObterTodasPorCpfEContaAsync(primeira.Titular.Cpf, "conta-1");
        IReadOnlyList<InscricaoNaListaDoDono> conta2 = await repo.ObterTodasPorCpfEContaAsync(primeira.Titular.Cpf, "conta-2");
        conta1.Select(i => i.Id).Should().Contain(primeira.Id).And.NotContain(segunda.Id);
        conta2.Select(i => i.Id).Should().Contain(segunda.Id).And.NotContain(primeira.Id);
    }

    [Fact]
    public async Task ObterTodasPorCpfEConta_RespostasCifradas_LeEstadoEOpcoesSemDecifrar()
    {
        CenarioDaInscricaoGravada cenario = new(fixture);
        Inscricao original = await GravarCanceladaAsync(cenario, Guid.CreateVersion7(), new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero), "001103");
        Inscricao gravada = await cenario.LerAsync(original.Id);
        ApoioDaPersistenciaDoProcessoSeletivo.CapturadorDeSql contador = new();
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        await using MonolitoDbContext contexto = Contexto(contador);
        IReadOnlyList<InscricaoNaListaDoDono> lista = await RepositoriosDaInscricaoDeTeste.Consultas(contexto, fixture, cifra)
            .ObterTodasPorCpfEContaAsync(gravada.Titular.Cpf, gravada.Titular.ContaId);
        InscricaoNaListaDoDono lida = lista.Single(i => i.Id == gravada.Id);
        lida.Estado.Should().Be(gravada.Estado);
        lida.VersaoFormularioId.Should().Be(gravada.Formulario.VersaoFormularioId);
        lida.Opcoes.Should().Be(gravada.Formulario.Preenchimento.Opcoes);
        contador.Comandos.Should().ContainSingle();
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
    }

    [Fact]
    public async Task ExisteArquivoDoDono_ConfereVinculosSemDecifrar()
    {
        CenarioDosArquivosDaInscricao arquivos = new(fixture);
        CenarioDosArquivosDaInscricao outros = new(fixture);
        await arquivos.GravarAsync();
        await outros.GravarAsync();
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        Guid processo = await contexto.Inscricoes.Where(i => i.Id == arquivos.InscricaoId).Select(i => i.ProcessoSeletivoId).SingleAsync();
        ConsultasDaInscricaoDoDono repo = RepositoriosDaInscricaoDeTeste.Consultas(contexto, fixture);
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        (await repo.ExisteArquivoDoDonoAsync(arquivos.ArquivoId, processo, cpf, "conta-1")).Should().BeTrue();
        (await repo.ExisteArquivoDoDonoAsync(arquivos.ArquivoId, processo, cpf, "outra-conta")).Should().BeFalse();
        (await repo.ExisteArquivoDoDonoAsync(arquivos.ArquivoId, Guid.CreateVersion7(), cpf, "conta-1")).Should().BeFalse();
        (await repo.ExisteArquivoDoDonoAsync(outros.ArquivoId, processo, cpf, "conta-1")).Should().BeFalse();
    }

    [Fact]
    public async Task ExisteArquivoDoDono_ConsultaExistenciaSemDecifrar()
    {
        CenarioDosArquivosDaInscricao arquivos = new(fixture);
        await arquivos.GravarAsync();
        Guid processo = await ProcessoAsync(arquivos.InscricaoId);
        GuardaDeConsulta guarda = new("EXISTS");
        await using MonolitoDbContext contexto = Contexto(guarda);
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        bool existe = await RepositoriosDaInscricaoDeTeste.Consultas(contexto, fixture, cifra)
            .ExisteArquivoDoDonoAsync(arquivos.ArquivoId, processo, PersonasDeTeste.FernandaDrumond, "conta-1");
        existe.Should().BeTrue();
        guarda.Consultas.Should().Be(1);
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
    }

    [Fact]
    public async Task ResolverArquivoDoDono_ContaDivergente_ConsultaSomenteExistencia()
    {
        CenarioDosArquivosDaInscricao arquivos = new(fixture);
        await arquivos.GravarAsync();
        Guid processo = await ProcessoAsync(arquivos.InscricaoId);
        GuardaDeConsulta guarda = new("EXISTS");
        await using MonolitoDbContext contexto = Contexto(guarda);
        IUniPlusEncryptionService cifra = Substitute.For<IUniPlusEncryptionService>();
        IUserContext usuario = UsuarioDeOutraConta();
        IDocumentoDaInscricaoRepository documentos = Substitute.For<IDocumentoDaInscricaoRepository>();
        AcessoAoDocumentoDaInscricao acesso = Acesso(contexto, cifra, documentos, usuario);
        Result<ArquivoDaApresentacao> resultado = await acesso.ResolverArquivoDoDonoAsync(processo, arquivos.ArquivoId, CancellationToken.None);
        resultado.Error.Should().Be(AcessoAoDocumentoDaInscricao.ArquivoNaoEncontrado);
        guarda.Consultas.Should().Be(1);
        await cifra.DidNotReceiveWithAnyArgs().DecryptAsync(default!, default!, default);
        await documentos.DidNotReceiveWithAnyArgs().ObterArquivoAsync(default, default);
    }

    [Fact]
    public async Task Guarda_ConsultaDeRespostas_RecusaLeitura()
    {
        GuardaDeConsulta guarda = new("SELECT");
        await using MonolitoDbContext contexto = Contexto(guarda);
        Func<Task> ler = async () => await contexto.RespostasDaInscricao.FirstOrDefaultAsync();
        await ler.Should().ThrowAsync<InvalidOperationException>();
    }

    private async Task<Guid> ProcessoAsync(Guid inscricaoId)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await contexto.Inscricoes.Where(i => i.Id == inscricaoId).Select(i => i.ProcessoSeletivoId).SingleAsync();
    }

    private static IUserContext UsuarioDeOutraConta()
    {
        IUserContext usuario = Substitute.For<IUserContext>();
        usuario.Cpf.Returns(PersonasDeTeste.FernandaDrumond.Valor);
        usuario.UserId.Returns("outra-conta");
        return usuario;
    }

    private AcessoAoDocumentoDaInscricao Acesso(MonolitoDbContext contexto, IUniPlusEncryptionService cifra,
        IDocumentoDaInscricaoRepository documentos, IUserContext usuario)
    {
        ConsultasDaInscricaoDoDono repo = RepositoriosDaInscricaoDeTeste.Consultas(contexto, fixture, cifra);
        return new(repo, documentos, usuario, null!, TimeProvider.System, new InscricaoDoDono(repo, usuario));
    }

    private MonolitoDbContext Contexto(DbCommandInterceptor guarda)
    {
        DbContextOptions<MonolitoDbContext> opcoes = new DbContextOptionsBuilder<MonolitoDbContext>(UniPlusDbContextOptionsExtensions.BuildDesignTimeOptions<MonolitoDbContext>(UniPlusDbContext.EsquemaDaPlataforma))
            .UseNpgsql(fixture.ConnectionString).AddInterceptors(guarda).Options;
        return new MonolitoDbContext(opcoes);
    }

    private sealed class GuardaDeConsulta(string trecho) : DbCommandInterceptor
    {
        public int Consultas { get; private set; }
        private static bool ProjecaoDoDono(string sql)
        {
            int fim = sql.IndexOf("FROM", StringComparison.OrdinalIgnoreCase);
            if (fim < 0) return false;
            string projecao = sql[..fim];
            return projecao.Contains("conta_id", StringComparison.OrdinalIgnoreCase)
                && projecao.Contains(".id", StringComparison.OrdinalIgnoreCase)
                && projecao.Count(static c => c == ',') == 1 && !projecao.Contains('*', StringComparison.Ordinal);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (++Consultas > 1 || !command.CommandText.Contains(trecho, StringComparison.OrdinalIgnoreCase)
                || (trecho == "SELECT" && !ProjecaoDoDono(command.CommandText)))
                throw new InvalidOperationException("Consulta de conteúdo antes da conferência do dono.");
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
