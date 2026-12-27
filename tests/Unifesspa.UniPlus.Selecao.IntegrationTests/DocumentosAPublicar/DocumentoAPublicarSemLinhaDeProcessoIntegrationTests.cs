namespace Unifesspa.UniPlus.Selecao.IntegrationTests.DocumentosAPublicar;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Time.Testing;

using Npgsql;

using Unifesspa.UniPlus.Application.Abstractions.ArquivosEnviados;
using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Infrastructure.Core.Storage;
using Unifesspa.UniPlus.IntegrationTests.Fixtures.Hosting;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Infrastructure.ExternalServices;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>
/// O documento a publicar guarda a identidade do dono, que antes da primeira publicação é a do rascunho e não tem linha
/// de processo: por isso nenhuma chave estrangeira liga a tabela ao processo. A única chave da tabela liga o arquivo
/// assinado ao PDF gerado pelo sistema, na própria tabela, e garante que o gerado existe; o código só aceita o assinado do
/// mesmo processo. O documento de dono sem linha grava, o pendente que ficou sem dono sai ao vencer, e a exclusão do
/// rascunho leva os documentos do dono e só eles.
/// </summary>
public sealed class DocumentoAPublicarSemLinhaDeProcessoIntegrationTests
    : IClassFixture<ProcessoSeletivoDbFixture>, IClassFixture<MinioContainerFixture>
{
    private const string TestBucket = "uniplus-documentos-sem-processo-test";
    private static readonly TimeSpan Vencido = -(RemocaoDeEnviosPendentesVencidos.Tolerancia + TimeSpan.FromMinutes(1));
    private static readonly byte[] Conteudo = [.. "%PDF-1.7 envio de teste"u8];

    private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private readonly ProcessoSeletivoDbFixture _db;
    private readonly ObjetosDeTesteNoMinio _storage;

    public DocumentoAPublicarSemLinhaDeProcessoIntegrationTests(ProcessoSeletivoDbFixture db, MinioContainerFixture minio)
    {
        ArgumentNullException.ThrowIfNull(db);
        _db = db;
        _storage = new ArmazenamentoDeTesteNoMinio(minio, TestBucket).ArquivosArmazenados();
    }

    [Fact(DisplayName = "O modelo não tem chave estrangeira do documento a publicar para o processo")]
    public async Task Modelo_SemChaveEstrangeira()
    {
        await using UniPlusDbContext contexto = _db.CreateDbContext();

        IForeignKey chave = contexto.Model.FindEntityType(typeof(DocumentoAPublicar))!.GetForeignKeys().Should().ContainSingle().Which;
        chave.Properties.Should().ContainSingle().Which.Name.Should().Be(nameof(DocumentoAPublicar.ArquivoGeradoId));
        chave.PrincipalEntityType.ClrType.Should().Be<DocumentoAPublicar>();
    }

    [Fact(DisplayName = "A única chave estrangeira da tabela do documento a publicar liga o arquivo assinado ao gerado")]
    public async Task Banco_SoTemAChaveDoArquivoGerado()
    {
        await using NpgsqlConnection conexao = new(_db.ConnectionString);
        await conexao.OpenAsync();
        await using NpgsqlCommand comando = new(
            "SELECT string_agg(conname || ' ' || (confrelid = conrelid)::text, ',') FROM pg_constraint "
            + "WHERE conrelid = 'selecao.documentos_a_publicar'::regclass AND contype = 'f'", conexao);

        (await comando.ExecuteScalarAsync()).Should().Be("fk_documentos_a_publicar_arquivo_gerado true");
    }

    [Fact(DisplayName = "O banco recusa apagar o arquivo gerado enquanto houver assinado ligado a ele")]
    public async Task Banco_GeradoComAssinado_NaoSeApaga()
    {
        (DocumentoAPublicar gerado, DocumentoAPublicar assinado) = GeradoComAssinado();
        await PersistirAsync(gerado, assinado);
        await using UniPlusDbContext contexto = _db.CreateDbContext();

        Func<Task> apagar = () => contexto.DocumentosAPublicar.Where(d => d.Id == gerado.Id).ExecuteDeleteAsync();

        (await apagar.Should().ThrowAsync<PostgresException>()).Which.ConstraintName.Should().Be("fk_documentos_a_publicar_arquivo_gerado");
    }

    [Fact(DisplayName = "A listagem dos assinados de outro processo não traz o assinado do arquivo gerado")]
    public async Task Listar_OutroProcesso_NaoTrazOAssinado()
    {
        (DocumentoAPublicar gerado, DocumentoAPublicar assinado) = GeradoComAssinado();
        await PersistirAsync(gerado, assinado);
        await using UniPlusDbContext leitura = _db.CreateDbContext();
        DocumentoAPublicarRepository repositorio = new(leitura);

        (await repositorio.ListarAssinadosDosArquivosAsync(Guid.CreateVersion7(), [gerado.Id])).Should().BeEmpty();
        (await repositorio.ListarAssinadosDosArquivosAsync(gerado.ProcessoSeletivoId, [gerado.Id])).Should().ContainSingle();
    }

    [Fact(DisplayName = "A exclusão do rascunho leva o arquivo gerado e o assinado ligado a ele")]
    public async Task RemoverDoProcesso_GeradoEAssinado_SaemJuntos()
    {
        (DocumentoAPublicar gerado, DocumentoAPublicar assinado) = GeradoComAssinado();
        await PersistirAsync(gerado, assinado);

        await RemoverDoDonoAsync(gerado.ProcessoSeletivoId);

        (await DocumentosDoDonoAsync(gerado.ProcessoSeletivoId)).Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento de um dono sem linha de processo grava e o índice por dono o encontra")]
    public async Task DocumentoDeDonoSemLinha_Grava()
    {
        DocumentoAPublicar documento = EnviosPendentesDeTeste.Documento(Guid.CreateVersion7());
        await PersistirAsync(documento);

        await using UniPlusDbContext leitura = _db.CreateDbContext();

        (await new DocumentoAPublicarRepository(leitura).ListarPorProcessoAsync(documento.ProcessoSeletivoId, null, faseId: null)).Should().ContainSingle()
            .Which.Id.Should().Be(documento.Id);
    }

    [Fact(DisplayName = "O pendente que ficou sem dono, criado em corrida com a exclusão do rascunho, é removido ao vencer")]
    public async Task PendenteSemDono_RemovidoAoVencer()
    {
        DocumentoAPublicar orfao = EnviosPendentesDeTeste.Documento(Guid.CreateVersion7(), Vencido, relogio: _relogio);
        await PersistirAsync(orfao);
        await GravarObjetosAsync(orfao);

        await RemocaoDePendentesDeTeste.ExecutarAsync(_db, _relogio);

        (await DocumentosDoDonoAsync(orfao.ProcessoSeletivoId)).Should().BeEmpty();
        (await _storage.ObterInfoAsync(orfao.ObjectKey)).Should().NotBeNull();
        (await _storage.ObterInfoAsync(orfao.ChaveDefinitivaPrevista)).Should().NotBeNull();
    }

    [Fact(DisplayName = "Remover os documentos do dono grava a remoção, devolve as chaves e preserva os de outro dono")]
    public async Task RemoverDoProcesso_LevaSoOsDoDono()
    {
        DocumentoAPublicar doDono = EnviosPendentesDeTeste.Documento(Guid.CreateVersion7());
        DocumentoAPublicar deOutro = EnviosPendentesDeTeste.Documento(Guid.CreateVersion7());
        await PersistirAsync(doDono, deOutro);

        IReadOnlyList<string> chaves = await RemoverDoDonoAsync(doDono.ProcessoSeletivoId);

        chaves.Should().BeEmpty();
        (await DocumentosDoDonoAsync(doDono.ProcessoSeletivoId)).Should().BeEmpty();
        (await DocumentosDoDonoAsync(deOutro.ProcessoSeletivoId)).Should().ContainSingle();
    }

    [Fact(DisplayName = "O documento confirmado devolve a chave definitiva e o pendente não devolve chave")]
    public async Task ChavesDeObjeto_SomenteConfirmadoDevolveChave()
    {
        Guid dono = Guid.CreateVersion7();
        DocumentoAPublicar pendente = EnviosPendentesDeTeste.Documento(dono);
        DocumentoAPublicar confirmado = EnviosPendentesDeTeste.Documento(dono);
        new Unifesspa.UniPlus.Testes.Compartilhado.DocumentoAPublicarConfirmadoDeTeste(confirmado).Confirmar(Conteudo.Length, new string('a', 64), TimeProvider.System).IsSuccess.Should().BeTrue();
        await PersistirAsync(pendente, confirmado);

        await using UniPlusDbContext leitura = _db.CreateDbContext();

        (await new DocumentoAPublicarRepository(leitura).RemoverDoProcessoAsync(dono)).Should().BeEquivalentTo(
            [confirmado.ObjectKeyConfirmado!]);
    }

    private (DocumentoAPublicar Gerado, DocumentoAPublicar Assinado) GeradoComAssinado()
    {
        DocumentoAPublicar gerado = DocumentoAPublicar.IniciarGerado(
            Guid.CreateVersion7(), "Resultado", FormatoDeDocumento.Pdf, _relogio.GetUtcNow().AddMinutes(10));
        gerado.RegistrarGerado(Conteudo.Length, new string('b', 64), _relogio.GetUtcNow());
        return (gerado, DocumentoAPublicar.IniciarAssinado(gerado, _relogio, TimeSpan.FromMinutes(15)));
    }

    private async Task GravarObjetosAsync(DocumentoAPublicar documento)
    {
        foreach (string chave in new[] { documento.ObjectKey, documento.ChaveDefinitivaPrevista })
        {
            await _storage.SalvarConteudoSeladoAsync(chave, Conteudo, TiposDeMidiaDeArquivo.Pdf);
            (await _storage.ObterInfoAsync(chave)).Should().NotBeNull();
        }
    }

    private async Task<IReadOnlyList<string>> RemoverDoDonoAsync(Guid dono)
    {
        await using UniPlusDbContext contexto = _db.CreateDbContext();
        IReadOnlyList<string> chaves = await new DocumentoAPublicarRepository(contexto).RemoverDoProcessoAsync(dono);
        await contexto.SaveChangesAsync();
        return chaves;
    }

    private async Task PersistirAsync(params DocumentoAPublicar[] documentos)
    {
        await using UniPlusDbContext contexto = _db.CreateDbContext();
        contexto.DocumentosAPublicar.AddRange(documentos);
        await contexto.SaveChangesAsync();
    }

    private async Task<IReadOnlyList<DocumentoAPublicar>> DocumentosDoDonoAsync(Guid dono)
    {
        await using UniPlusDbContext leitura = _db.CreateDbContext();
        return await leitura.DocumentosAPublicar.AsNoTracking().Where(d => d.ProcessoSeletivoId == dono).ToListAsync();
    }

}
