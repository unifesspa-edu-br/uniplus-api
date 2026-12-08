namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Queries.ModelosDeDocumento;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Configuracao.Application.DTOs;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Application.Queries.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Pagination;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ConsultasDoModeloDeDocumentoTests
{
    private static readonly TimeProvider Relogio = CriarRelogio();
    private readonly IModeloDeDocumentoRepository _repository = Substitute.For<IModeloDeDocumentoRepository>();

    [Fact]
    public async Task Obter_ModeloAusente_RetornaNaoEncontrado()
    {
        Result<ModeloDeDocumentoDoCadastroDto> resultado = await ObterModeloDeDocumentoQueryHandler.Handle(new(Guid.NewGuid()), _repository, default);
        resultado.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NaoEncontrado);
    }

    [Fact]
    public async Task Obter_ArquivosEmVariasSituacoes_OmitePendentesERetirados()
    {
        TipoDocumento tipo = CriarTipo();
        ModeloDeDocumento modelo = CriarModelo(tipo.Id);
        AdicionarArquivos(modelo);
        AdicionarVerificados(modelo);
        PrepararTipo(tipo);
        _repository.ObterPorIdParaLeituraAsync(modelo.Id, default).Returns(modelo);
        Result<ModeloDeDocumentoDoCadastroDto> resultado = await ObterModeloDeDocumentoQueryHandler.Handle(new(modelo.Id), _repository, default);
        resultado.Value!.Arquivos.Select(a => a.Situacao.Codigo).Should().BeEquivalentTo("CONFIRMADO", "EM_VERIFICACAO", "RECUSADO", "REENVIO_NECESSARIO");
        resultado.Value.TipoDeDocumento.Codigo.Should().Be("RG");
        resultado.Value.Situacao.Codigo.Should().Be("INATIVO");
    }

    [Fact]
    public async Task Listar_FiltroEContinuacao_EncaminhaEProjetaOsItens()
    {
        TipoDocumento tipo = CriarTipo();
        ModeloDeDocumento modelo = CriarModelo(tipo.Id);
        AdicionarArquivos(modelo);
        AdicionarVerificados(modelo);
        FiltroDosModelosDeDocumento filtro = new(tipo.Id, SituacaoDoModeloDeDocumento.Inativo);
        PrepararTipo(tipo);
        _repository.ListarPaginadoAsync(filtro, "chave", modelo.Id, 10, PaginationDirection.Next, default).Returns((new List<ModeloDeDocumento> { modelo }, null, ("proximo", modelo.Id)));
        ListarModelosDeDocumentoResult resultado = await ListarModelosDeDocumentoQueryHandler.Handle(
            new(filtro, "chave", modelo.Id, 10, PaginationDirection.Next), _repository, default);
        resultado.Items.Should().ContainSingle().Which.TipoDeDocumento.Codigo.Should().Be("RG");
        resultado.Items[0].Arquivos.Select(a => a.Situacao.Codigo).Should().BeEquivalentTo("CONFIRMADO", "EM_VERIFICACAO", "RECUSADO", "REENVIO_NECESSARIO");
        resultado.Proximo.Should().Be(("proximo", modelo.Id));
    }

    private static void AdicionarVerificados(ModeloDeDocumento modelo)
    {
        ArquivoDoModeloDeDocumento emVerificacao = modelo.IniciarEnvio("XLSX", "arquivo", Relogio, TimeSpan.FromMinutes(5)).Value!;
        modelo.EnviarParaVerificacao(emVerificacao, "etag");
        ArquivoDoModeloDeDocumento recusado = modelo.IniciarEnvio("ODT", "arquivo", Relogio, TimeSpan.FromMinutes(5)).Value!;
        modelo.EnviarParaVerificacao(recusado, "etag");
        modelo.RegistrarResultadoDaVerificacao(recusado.Id, MotivoDeRecusaDoArquivo.PdfComSenha);
        ArquivoDoModeloDeDocumento reenvio = modelo.IniciarEnvio("DOCX", "arquivo", Relogio, TimeSpan.FromMinutes(5)).Value!;
        modelo.EnviarParaVerificacao(reenvio, "etag");
        modelo.RegistrarResultadoDaVerificacao(reenvio.Id);
    }

    private static TimeProvider CriarRelogio()
    {
        TimeProvider relogio = Substitute.For<TimeProvider>();
        relogio.GetUtcNow().Returns(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        return relogio;
    }

    private void PrepararTipo(TipoDocumento tipo) => _repository.ObterTiposAsync(Arg.Any<IReadOnlyCollection<Guid>>(), default)
        .Returns(new Dictionary<Guid, TipoDocumento> { [tipo.Id] = tipo });

    private static ModeloDeDocumento CriarModelo(Guid tipoId) => ModeloDeDocumento.Cadastrar(new("Modelo", null, tipoId)).Value!;

    private static TipoDocumento CriarTipo() => TipoDocumento.Criar(new DeclaracaoDoTipoDocumento("RG", "Identidade", null,
        "IDENTIFICACAO", ["PDF"], 10 * 1024 * 1024, ClassificacaoDeProtecao.Pessoal, "Comprovação documental.",
        HipoteseLegalTratamento.CumprimentoObrigacaoLegal)).Value!;

    private static void AdicionarArquivos(ModeloDeDocumento modelo)
    {
        ArquivoDoModeloDeDocumento confirmado = modelo.IniciarEnvio("PDF", "arquivo", Relogio, TimeSpan.FromMinutes(5)).Value!;
        modelo.EnviarParaVerificacao(confirmado, "etag");
        modelo.RegistrarResultadoDaVerificacao(confirmado.Id, 42, new string('a', 64), Relogio.GetUtcNow(), confirmado.ChaveDefinitivaPrevista);
        ArquivoDoModeloDeDocumento retirado = modelo.IniciarEnvio("DOCX", "arquivo", Relogio, TimeSpan.FromMinutes(5)).Value!;
        modelo.EnviarParaVerificacao(retirado, "etag");
        modelo.RegistrarResultadoDaVerificacao(retirado.Id, 42, new string('a', 64), Relogio.GetUtcNow(), retirado.ChaveDefinitivaPrevista);
        modelo.Retirar(retirado, Relogio);
        modelo.IniciarEnvio("ODS", "arquivo", Relogio, TimeSpan.FromMinutes(5));
    }
}
