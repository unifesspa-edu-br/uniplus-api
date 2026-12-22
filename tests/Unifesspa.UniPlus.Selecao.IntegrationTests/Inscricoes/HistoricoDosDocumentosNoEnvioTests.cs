namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>O que cada envio registra dos documentos quando nenhum arquivo é trocado por correção (ADR-0141).</summary>
[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class HistoricoDosDocumentosNoEnvioTests : IDisposable
{
    private const string Familia = "COMPOSICAO_FAMILIAR";
    private const string Pessoa = "membro-1";
    private static readonly string Hash = new('a', 64);

    private readonly FakeTimeProvider _relogio = new(new DateTimeOffset(2026, 1, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly CenarioDeInscricaoPublicada _cenario;
    private readonly UniPlusDbContext _leitura;
    private ProcessoSeletivo _processo = null!;
    private Guid _inscricaoId;

    public HistoricoDosDocumentosNoEnvioTests(InscricaoDbFixture fixture)
    {
        _cenario = new CenarioDeInscricaoPublicada(fixture, _relogio);
        _leitura = _cenario.CriarDbContext();
    }

    public void Dispose() => _leitura.Dispose();

    [Fact(DisplayName = "O primeiro envio registra o arquivo que consta do comprovante, com autoria, instante, fase e dados do documento")]
    public async Task PrimeiroEnvio_RegistraOArquivoEnviado()
    {
        InscricaoRequest pedido = await PrepararAsync(nameof(PrimeiroEnvio_RegistraOArquivoEnviado));
        ArquivoDaApresentacao arquivo = await GravarArquivoAsync(verificado: true);

        await EnviarAsync(pedido);

        PreenchimentoDoFormularioRecord preenchimento = await _leitura.PreenchimentosDoFormulario.AsNoTracking().SingleAsync(p => p.InscricaoId == _inscricaoId);
        HistoricoDoDocumento registro = (await HistoricoAsync()).Should().ContainSingle().Which;
        registro.Should().Be(ComDadosDoDocumento(DoUltimoEnvio(registro.Id, preenchimento), arquivo));
    }

    private HistoricoDoDocumento DoUltimoEnvio(Guid id, PreenchimentoDoFormularioRecord preenchimento) => new()
    {
        Id = id,
        InscricaoId = _inscricaoId,
        PreenchimentoId = preenchimento.Id,
        FaseChave = preenchimento.FaseChave,
        Autoria = AutoriaDoHistorico.PessoaCandidata,
        Conta = "conta-fernanda-drumond",
        RegistradoEm = _relogio.GetUtcNow(),
    };

    private HistoricoDoDocumento ComDadosDoDocumento(HistoricoDoDocumento registro, ArquivoDaApresentacao arquivo) => registro with
    {
        DocumentoId = arquivo.ApresentacaoId!.Value,
        ArquivoId = arquivo.Id,
        ExigenciaId = _processo.DocumentosExigidos.Single().Id,
        TipoDocumentoCodigo = "DOCUMENTO_DE_TESTE",
        NomeDoDocumento = "Documento de teste",
        Formato = FormatoPermitido.Pdf,
        TamanhoBytes = 1024,
        HashSha256 = Hash,
        Operacao = OperacaoDoHistoricoDoDocumento.Enviado,
    };

    [Fact(DisplayName = "O reenvio sem mudança nos arquivos não registra nada")]
    public async Task Reenvio_MesmosArquivos_NaoRegistra()
    {
        InscricaoRequest pedido = await PrepararAsync(nameof(Reenvio_MesmosArquivos_NaoRegistra));
        await GravarArquivoAsync(verificado: true);
        await EnviarAsync(pedido);

        await EnviarAsync(pedido);

        (await HistoricoAsync()).Should().ContainSingle();
    }

    [Fact(DisplayName = "O arquivo em verificação no primeiro envio só é registrado no envio de que passa a constar")]
    public async Task PrimeiroEnvio_ArquivoEmVerificacao_RegistraQuandoPassaAConstar()
    {
        InscricaoRequest pedido = await PrepararAsync(nameof(PrimeiroEnvio_ArquivoEmVerificacao_RegistraQuandoPassaAConstar));
        ArquivoDaApresentacao arquivo = await GravarArquivoAsync(verificado: false);
        await EnviarAsync(pedido);
        (await HistoricoAsync()).Should().BeEmpty();
        await VerificarAsync(arquivo.Id);

        await EnviarAsync(pedido);

        HistoricoDoDocumento registro = (await HistoricoAsync()).Should().ContainSingle().Which;
        registro.ArquivoId.Should().Be(arquivo.Id);
        registro.Operacao.Should().Be(OperacaoDoHistoricoDoDocumento.Enviado);
        registro.RegistradoEm.Should().Be(_relogio.GetUtcNow());
    }

    [Fact(DisplayName = "O arquivo que deixa de constar de um envio e volta em outro, sempre guardado, não gera registro novo")]
    public async Task ArquivoSaiDoComprovanteEVolta_NaoRegistraDeNovo()
    {
        InscricaoRequest pedido = await PrepararAsync(nameof(ArquivoSaiDoComprovanteEVolta_NaoRegistraDeNovo));
        await GravarArquivoAsync(verificado: true);
        await EnviarAsync(pedido);
        await EnviarAsync(pedido, comArquivos: false);
        (await HistoricoAsync()).Should().ContainSingle("o arquivo continua guardado");

        await EnviarAsync(pedido);

        (await _cenario.RelerAsync(_processo.Id)).Comprovantes.Select(static c => c.Documentos.Sum(static d => d.Arquivos.Count))
            .Should().BeEquivalentTo([1, 0, 1]);
        (await HistoricoAsync()).Should().ContainSingle("o arquivo já consta do primeiro comprovante");
    }

    [Theory(DisplayName = "Retirar a pessoa da família registra a remoção do documento e das respostas dela")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reenvio_SemAPessoa_RegistraDocumentoERespostasRemovidos(bool apresentado)
    {
        InscricaoRequest pedido = await PrepararAsync(nameof(Reenvio_SemAPessoa_RegistraDocumentoERespostasRemovidos) + apresentado, porPessoa: true);
        ArquivoDaApresentacao arquivo = await GravarArquivoAsync(verificado: true, Pessoa);
        await EnviarAsync(pedido);
        Guid ocorrencia = await _leitura.OcorrenciasDeGrupoDaInscricao.Where(p => p.InscricaoId == _inscricaoId).Select(static p => p.Id).SingleAsync();
        if (apresentado) await MarcarApresentadoAsync(arquivo.Id);

        await EnviarAsync(pedido with { Grupos = new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(StringComparer.Ordinal) { [Familia] = [] } });

        List<HistoricoDoDocumento> historico = await HistoricoAsync();
        historico.Select(static h => h.Operacao).Should().Equal(OperacaoDoHistoricoDoDocumento.Enviado, OperacaoDoHistoricoDoDocumento.Removido);
        historico.Should().OnlyContain(h => h.ArquivoId == arquivo.Id && h.GrupoCodigo == Familia && h.MembroId == Pessoa && h.OcorrenciaId == ocorrencia && h.HashSha256 == Hash);
        (await OperacoesNasRespostasDaPessoaAsync()).Should().NotBeEmpty().And.OnlyContain(static o => o == OperacaoDoHistoricoDaResposta.Removido);
    }

    /// <summary>O que o último envio registrou nas respostas da pessoa da família.</summary>
    private Task<List<OperacaoDoHistoricoDaResposta>> OperacoesNasRespostasDaPessoaAsync()
    {
        DateTimeOffset ultimoEnvio = _relogio.GetUtcNow();
        return _leitura.Set<HistoricoDaResposta>().Where(h => h.InscricaoId == _inscricaoId && h.RegistradoEm == ultimoEnvio && h.MembroId == Pessoa)
            .Select(static h => h.Operacao).ToListAsync();
    }

    [Fact(DisplayName = "Rascunho, envio recusado e cancelamento não registram documento")]
    public async Task RascunhoRecusaECancelamento_NaoRegistram()
    {
        InscricaoRequest pedido = await PrepararAsync(nameof(RascunhoRecusaECancelamento_NaoRegistram));
        await GravarArquivoAsync(verificado: true);
        (await TentarEnviarAsync(pedido with { Aceites = [] })).IsFailure.Should().BeTrue();
        (await HistoricoAsync()).Should().BeEmpty();
        await EnviarAsync(pedido);

        (await TentarEnviarAsync(pedido with { Aceites = [] })).IsFailure.Should().BeTrue();
        await CancelarAsync();

        (await HistoricoAsync()).Should().ContainSingle();
    }

    private async Task<InscricaoRequest> PrepararAsync(string nome, bool porPessoa = false)
    {
        _processo = ProcessosDeInscricaoDeTeste.NovoProcessoDeInscricao(nome);
        ExigirDocumentoFacultativo(porPessoa);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        (_, InscricaoDto inscricao) = await _cenario.PublicarEIniciarAsync(db, _processo, PersonasDeTeste.FernandaDrumond);
        _inscricaoId = inscricao.Id;
        InscricaoRequest pedido = CenarioDeInscricaoPublicada.PedidoDeEnvio(_processo, new Dictionary<string, JsonElement>());
        Result<InscricaoDto> rascunho = await _cenario.SalvarAsync(db, _processo.Id, pedido, inscricao.ETag);
        rascunho.IsSuccess.Should().BeTrue(rascunho.Error?.Message);
        return pedido;
    }

    private void ExigirDocumentoFacultativo(bool porPessoa)
    {
        DocumentoExigido exigencia = new DocumentoExigidoBuilder().ComTipo(new CopiaDoTipoDeDocumento(
            Guid.CreateVersion7(), "DOCUMENTO_DE_TESTE", "Documento de teste", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(_processo.CronogramaFases.Single().Id, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)))
            .ComIndeferimento(new IndeferimentoDoDocumento(false, null, []))
            .ComRequisitos(RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(false, [("PDF", null)]).Value!)).Construir();
        _processo.DefinirDocumentosExigidos([RegraDeComprovacao.CriarRegraDeDocumento(exigencia, 0, grupoDoFormularioParaRepeticao: porPessoa ? Familia : null).Value!])
            .IsSuccess.Should().BeTrue();
    }

    private async Task<ArquivoDaApresentacao> GravarArquivoAsync(bool verificado, string? pessoa = null)
    {
        DocumentoExigido exigencia = _processo.DocumentosExigidos.Single();
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        Guid preenchimento = await db.PreenchimentosDoFormulario.Where(p => p.InscricaoId == _inscricaoId).Select(static p => p.Id).SingleAsync();
        ApresentacaoDeDocumento documento = ApresentacaoDeDocumento.Criar(_inscricaoId, preenchimento, exigencia, pessoa is null ? null : Familia, pessoa).Value!;
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DoPreenchimento(documento.Id), _inscricaoId, exigencia, "application/pdf", 1024, _relogio, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("etag", _relogio).IsSuccess.Should().BeTrue();
        if (verificado) arquivo.RegistrarVerificado(1024, Hash, FormatoPermitido.Pdf).Should().BeTrue();
        db.ApresentacoesDeDocumento.Add(documento);
        db.ArquivosDaApresentacao.Add(arquivo);
        await db.SaveChangesAsync();
        return arquivo;
    }

    private async Task VerificarAsync(Guid arquivoId)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ArquivoDaApresentacao arquivo = await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == arquivoId);
        arquivo.RegistrarVerificado(1024, Hash, FormatoPermitido.Pdf).Should().BeTrue();
        await db.SaveChangesAsync();
    }

    private async Task MarcarApresentadoAsync(Guid arquivoId)
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ArquivoDaApresentacao arquivo = await db.ArquivosDaApresentacao.SingleAsync(a => a.Id == arquivoId);
        arquivo.ApresentarNoFimDoPrazo(_relogio.GetUtcNow());
        await db.SaveChangesAsync();
    }

    private async Task EnviarAsync(InscricaoRequest pedido, bool comArquivos = true)
    {
        Result<ReciboDaInscricaoDto> envio = await TentarEnviarAsync(pedido, comArquivos);
        envio.IsSuccess.Should().BeTrue(string.Join("; ", envio.Errors.Select(static e => $"{e.Field}: {e.Error.Message}")));
    }

    // Sem os arquivos, o envio enxerga o documento como não apresentado, e o comprovante sai sem ele.
    private async Task<Result<ReciboDaInscricaoDto>> TentarEnviarAsync(InscricaoRequest pedido, bool comArquivos = true)
    {
        _relogio.Advance(TimeSpan.FromMinutes(1));
        (Inscricao atual, _) = await _cenario.RelerAsync(_processo.Id);
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        return await _cenario.EnviarAsync(db, _processo.Id, pedido, atual.ETag, "00004078",
            documentos: comArquivos ? new DocumentoDaInscricaoRepository(db) : null);
    }

    private async Task CancelarAsync()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        InscricaoRepository repositorio = _cenario.NovoRepositorioDeInscricao(db);
        Inscricao inscricao = (await repositorio.ObterPorIdAsync(_inscricaoId))!;
        inscricao.Cancelar(null, "conta-fernanda-drumond", _relogio.GetUtcNow(), CenarioDaInscricaoGravada.PrecondicaoDe(inscricao)).IsSuccess.Should().BeTrue();
        await repositorio.AtualizarAsync(inscricao);
        await db.SaveChangesAsync();
    }

    private Task<List<HistoricoDoDocumento>> HistoricoAsync() =>
        _leitura.Set<HistoricoDoDocumento>().AsNoTracking().Where(h => h.InscricaoId == _inscricaoId).OrderBy(static h => h.RegistradoEm).ToListAsync();
}
