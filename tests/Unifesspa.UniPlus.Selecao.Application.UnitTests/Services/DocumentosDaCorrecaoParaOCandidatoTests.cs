namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class DocumentosDaCorrecaoParaOCandidatoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();
    private Guid _inscricaoId => _inscricao.Id;
    private readonly Inscricao _inscricao;

    public DocumentosDaCorrecaoParaOCandidatoTests() => _inscricao = _cenario.Rascunho();
    private readonly IDocumentoDaInscricaoRepository _repositorio = Substitute.For<IDocumentoDaInscricaoRepository>();
    private readonly DocumentoExigido _exigencia = DocumentoExigidoDeTeste.Novo().ComTipo("LAUDO", "Laudo", "CAT").Criar().Value!;

    [Fact]
    public async Task CarregarParaOCandidato_ArquivoDaCorrecao_IncluiArquivoIdentificado()
    {
        ArquivoDaApresentacao arquivo = PrepararArquivo();
        ArquivosDaInscricao candidato = await Leitura().CarregarParaOCandidatoAsync(_inscricao, new CorrecoesDaInscricao(_inscricaoId, new Dictionary<string, Guid>(StringComparer.Ordinal), []), DivulgacaoDeTeste.DentroDoPeriodo, CancellationToken.None);
        candidato.ParaOCandidato().Should().ContainSingle().Which.DaCorrecaoPendente.Should().BeTrue();
        candidato.ParaOCandidato().Single().ApresentacaoId.Should().Be(arquivo.ApresentacaoDaCorrecaoPendenteId!.Value);
    }

    [Fact]
    public async Task Carregar_ArquivoDaCorrecaoVerificado_NaoAlteraVisaoEnviada()
    {
        PrepararArquivo().RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf);
        ArquivosDaInscricao enviados = await Leitura().CarregarAsync(_inscricaoId, null, CancellationToken.None);
        enviados.Verificados().Should().BeEmpty();
        enviados.ApresentacoesVerificadas().Should().BeEmpty();
        enviados.EmVerificacao().Should().BeEmpty();
    }

    [Fact]
    public async Task Carregar_CorrecaoSelecionada_IncluiArquivoVerificado()
    {
        Guid preenchimento = Guid.NewGuid();
        CorrecaoPendente correcao = CorrecaoPendente.Criar(_inscricaoId, preenchimento, _inscricao.Formulario);
        ArquivoDaApresentacao arquivo = PrepararArquivo(correcao.Id);
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf);
        CorrecoesDaInscricao selecionadas = new(_inscricaoId, new Dictionary<string, Guid>(StringComparer.Ordinal) { ["INSCRICAO"] = preenchimento }, [correcao]);
        ArquivosDaInscricao enviados = await Leitura().CarregarAsync(_inscricaoId, selecionadas, CancellationToken.None);
        enviados.Verificados().Should().ContainSingle();
    }

    [Fact]
    public async Task Carregar_CorrecaoForaDaSelecao_NaoIncluiArquivo()
    {
        ArquivoDaApresentacao arquivo = PrepararArquivo();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf);
        CorrecoesDaInscricao selecionadas = new(_inscricaoId, new Dictionary<string, Guid>(StringComparer.Ordinal), []);
        ArquivosDaInscricao enviados = await Leitura().CarregarAsync(_inscricaoId, selecionadas, CancellationToken.None);
        enviados.Verificados().Should().BeEmpty();
        enviados.ApresentacoesVerificadas().Should().BeEmpty();
    }

    [Theory]
    [InlineData(null, SituacaoDoDocumento.Satisfeita, false)]
    [InlineData("outra", SituacaoDoDocumento.Satisfeita, false)]
    [InlineData("nova", SituacaoDoDocumento.NaoExigido, false)]
    [InlineData("nova", SituacaoDoDocumento.Satisfeita, true)]
    public void ParaOEnvio_ArquivoDeMembro_ConsideraSomenteExigenciaAplicavel(string? ocorrencia, SituacaoDoDocumento situacao, bool incluido)
    {
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(Guid.NewGuid(), _exigencia, "nova");
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DaCorrecaoPendente(documento.Id),
            _inscricaoId, _exigencia, "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        ArquivosDaInscricao arquivos = ArquivosDaInscricao.Criar(new Dictionary<Guid, IDocumentoDaInscricao> { [documento.Id] = documento }, [arquivo], null, new Dictionary<Guid, string>(), null);
        DocumentoAvaliado avaliado = new(_exigencia, situacao, "FAMILIA", ocorrencia, [], "FAMILIA");
        DocumentosDaInscricao avaliacao = new([avaliado], new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), [])
        { CodigosDosFormulariosAvaliados = [_exigencia.FormularioCodigo] };
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = new() { ["FAMILIA"] = [new("nova", new Dictionary<string, System.Text.Json.JsonElement>())] };
        arquivos.ParaOEnvio(avaliacao, grupos).Arquivos.Should().HaveCount(incluido ? 1 : 0);
        arquivos.Arquivos.Should().ContainSingle();
    }

    [Theory]
    [InlineData(SituacaoDoDocumento.NaoExigido, false)]
    [InlineData(SituacaoDoDocumento.Pendente, true)]
    [InlineData(SituacaoDoDocumento.Satisfeita, true)]
    public void ParaOEnvio_ArquivoSemMembro_ConsideraSituacaoDaExigencia(SituacaoDoDocumento situacao, bool incluido)
    {
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(Guid.NewGuid(), _exigencia, null);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DaCorrecaoPendente(documento.Id),
            _inscricaoId, _exigencia, "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        ArquivosDaInscricao arquivos = ArquivosDaInscricao.Criar(new Dictionary<Guid, IDocumentoDaInscricao> { [documento.Id] = documento }, [arquivo], null, new Dictionary<Guid, string>(), null);
        DocumentoAvaliado avaliado = new(_exigencia, situacao, null, null, [], null);
        DocumentosDaInscricao avaliacao = new([avaliado], new Dictionary<Guid, IReadOnlyList<PendenciaDaAvaliacao>>(), [])
        { CodigosDosFormulariosAvaliados = [_exigencia.FormularioCodigo] };
        arquivos.ParaOEnvio(avaliacao, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>()).Arquivos.Should().HaveCount(incluido ? 1 : 0);
        arquivos.Arquivos.Should().ContainSingle();
    }

    [Fact]
    public async Task Emitir_ArquivoDaCorrecaoVerificado_UsaNomeDoDocumento()
    {
        ArquivoDaApresentacao arquivo = PrepararArquivo();
        arquivo.RegistrarVerificado(1024, new string('a', 64), FormatoPermitido.Pdf);
        IArquivoDoCandidatoStorage storage = Substitute.For<IArquivoDoCandidatoStorage>();
        storage.GerarUrlLeituraAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns("https://armazenamento.exemplo/leitura");
        Result<AcessoArquivoDoCandidatoDto> resultado = await new EmissaoDoAcessoAoArquivo(Leitura(), storage, TimeProvider.System)
            .EmitirAsync(arquivo, FormaDeEntregaDoArquivo.ParaBaixar, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue();
        await storage.Received(1).GerarUrlLeituraAsync(arquivo.ChaveDefinitiva!, "Arquivo 1 - Laudo - aaaaaaaa.pdf", Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    private DocumentosEnviadosDaInscricao Leitura() => new(_repositorio, Substitute.For<ICorrecaoPendenteRepository>(), _cenario.ResolverPermissao());

    private ArquivoDaApresentacao PrepararArquivo(Guid? correcaoId = null)
    {
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(correcaoId ?? Guid.NewGuid(), _exigencia, null);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DaCorrecaoPendente(documento.Id),
            _inscricaoId, _exigencia, "application/pdf", 1024, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("\"etag\"", TimeProvider.System).IsSuccess.Should().BeTrue();
        _repositorio.ListarDocumentosDaCorrecaoAsync(_inscricaoId, Arg.Any<CancellationToken>()).Returns([documento]);
        _repositorio.ListarArquivosDaInscricaoAsync(_inscricaoId, Arg.Any<CancellationToken>()).Returns([arquivo]);
        return arquivo;
    }
}
