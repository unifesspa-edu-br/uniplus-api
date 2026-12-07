namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.ModelosDeDocumento;

using AwesomeAssertions;

using Microsoft.Extensions.Time.Testing;

using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class ModeloDeDocumentoTests
{
    private static readonly TimeProvider Clock = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddTicks(9));
    private static readonly Guid Tipo = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public void CadastrarEAlterar_DeclaracaoInvalida_AcumulamRecusasNaMesmaOrdem()
    {
        DeclaracaoDoModeloDeDocumento invalida = new(new string('a', 201), new string('b', 1001), null);
        Result<ModeloDeDocumento> criacao = ModeloDeDocumento.Cadastrar(invalida);
        Result alteracao = Criar().Alterar(invalida);
        string[] esperados = [ModeloDeDocumentoDoCadastroErrorCodes.NomeTamanho, ModeloDeDocumentoDoCadastroErrorCodes.DescricaoTamanho, ModeloDeDocumentoDoCadastroErrorCodes.TipoDocumentoObrigatorio];
        criacao.Errors.Select(e => e.Error.Code).Should().Equal(esperados);
        alteracao.Errors.Select(e => e.Error.Code).Should().Equal(esperados);
        ModeloDeDocumento.Cadastrar(new(" ", null, Tipo)).Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.NomeObrigatorio);
    }

    [Fact]
    public void Ativar_SemArquivo_RecusaEInativacaoEhIdempotente()
    {
        ModeloDeDocumento modelo = Criar();
        modelo.Situacao.Should().Be(SituacaoDoModeloDeDocumento.Inativo);
        modelo.Ativar(Clock).Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.SemArquivoConfirmado);
        modelo.Inativar();
        modelo.Situacao.Should().Be(SituacaoDoModeloDeDocumento.Inativo);
    }

    [Fact]
    public void Confirmar_DoisPendentesDoMesmoFormato_SomentePrimeiroEhConfirmado()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento primeiro = Iniciar(modelo, "PDF");
        ArquivoDoModeloDeDocumento segundo = Iniciar(modelo, "PDF");
        Confirmar(modelo, primeiro);
        modelo.PrepararConfirmacao(segundo).Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.FormatoJaExisteNoModelo);
        modelo.EnviarParaVerificacao(segundo, "etag").IsFailure.Should().BeTrue();
        modelo.IniciarEnvio("PDF", "outro", Clock, TimeSpan.FromMinutes(1)).IsFailure.Should().BeTrue();
        segundo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Pendente);
    }

    [Fact]
    public void Retirar_AtivoComUmArquivo_RecusaAteInativar()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = Iniciar(modelo, "PDF");
        Confirmar(modelo, arquivo);
        modelo.Ativar(Clock).IsSuccess.Should().BeTrue();
        modelo.Ativar(Clock).IsSuccess.Should().BeTrue();
        Result retirada = modelo.Retirar(arquivo, Clock);
        retirada.Error!.Code.Should().Be(ModeloDeDocumentoDoCadastroErrorCodes.UltimoArquivoDeModeloAtivo);
        retirada.Error.Message.Should().Be("Não é possível retirar o último arquivo de um modelo ativo. Acrescente antes um arquivo de outro formato e só então retire este; ou ative outro modelo do mesmo tipo, que inativa o anterior sozinho; ou inative este modelo.");
        modelo.Inativar();
        modelo.Retirar(arquivo, Clock).IsSuccess.Should().BeTrue();
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Retirado);
        modelo.PrepararConfirmacao(arquivo).IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Alterar_TipoDeModeloAtivo_AceitaMesmoTipoERecusaOutro()
    {
        ModeloDeDocumento modelo = Criar();
        Confirmar(modelo, Iniciar(modelo, "PDF"));
        modelo.Ativar(Clock);
        modelo.Alterar(new("Novo", null, Tipo)).IsSuccess.Should().BeTrue();
        modelo.Alterar(new("Outro", null, Guid.NewGuid())).IsFailure.Should().BeTrue();
        modelo.Nome.Should().Be("Novo");
        modelo.Inativar();
        modelo.Alterar(new("Outro", null, Guid.NewGuid())).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Envio_NomeDeArquivoInvalido_InformaOLimiteEOsSinaisNaoAceitos()
    {
        string mensagem = Criar().IniciarEnvio("PDF", "/", Clock, TimeSpan.Zero).Errors.Single().Error.Message;
        mensagem.Should().Contain("mais de 120 caracteres contando a extensão")
            .And.Contain("barra (/)")
            .And.Contain("caracteres de comando que não aparecem na tela, como quebra de linha e tabulação");
    }

    [Fact]
    public void Envio_FormatoENomeInvalidos_AcumulamEInstantesSaoTruncados()
    {
        ModeloDeDocumento modelo = Criar();
        modelo.IniciarEnvio("NAO", "/", Clock, TimeSpan.Zero).Errors.Select(e => e.Error.Code).Should().Equal(ModeloDeDocumentoDoCadastroErrorCodes.FormatoNaoAceito, ModeloDeDocumentoDoCadastroErrorCodes.NomeArquivoInvalido);
        ArquivoDoModeloDeDocumento arquivo = Iniciar(modelo, "DOCX");
        Confirmar(modelo, arquivo);
        (arquivo.ExpiraEm.Ticks % 10).Should().Be(0, "porque a parte fracionária foi truncada");
        (arquivo.ConfirmadoEm!.Value.Ticks % 10).Should().Be(0);
    }

    [Fact]
    public void EnvioConfirmacaoERetirada_RelogioComFracoes_RegistramInstantesExatosEmMicrossegundos()
    {
        DateTimeOffset inicio = new DateTimeOffset(2031, 2, 3, 4, 5, 6, TimeSpan.Zero).AddTicks(1234567);
        FakeTimeProvider clock = new(inicio);
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", clock, TimeSpan.FromMinutes(17)).Value!;
        arquivo.ExpiraEm.Should().Be(new DateTimeOffset(2031, 2, 3, 4, 22, 6, TimeSpan.Zero).AddTicks(1234560));
        clock.Advance(TimeSpan.FromSeconds(3));
        modelo.EnviarParaVerificacao(arquivo, "etag").IsSuccess.Should().BeTrue();
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 1, new string('a', 64), clock.GetUtcNow(), arquivo.ChaveDefinitivaPrevista).Should().BeTrue();
        arquivo.ConfirmadoEm.Should().Be(new DateTimeOffset(2031, 2, 3, 4, 5, 9, TimeSpan.Zero).AddTicks(1234560));
        clock.Advance(TimeSpan.FromSeconds(5));
        modelo.Retirar(arquivo, clock).IsSuccess.Should().BeTrue();
        arquivo.RetiradoEm.Should().Be(new DateTimeOffset(2031, 2, 3, 4, 5, 14, TimeSpan.Zero).AddTicks(1234560));
    }

    [Fact]
    public void Confirmar_NovoFormatoEmModeloAtivo_ConfirmaArquivoEMantemModeloAtivo()
    {
        ModeloDeDocumento modelo = Criar();
        Confirmar(modelo, Iniciar(modelo, "PDF"));
        modelo.Ativar(Clock).IsSuccess.Should().BeTrue();
        ArquivoDoModeloDeDocumento novo = Iniciar(modelo, "DOCX");
        Confirmar(modelo, novo);
        novo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Confirmado);
        modelo.Situacao.Should().Be(SituacaoDoModeloDeDocumento.Ativo);
    }

    [Fact]
    public void Retirar_AtivoComDoisArquivos_PermiteRetirarEEnviarFormatoNovamente()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento pdf = Iniciar(modelo, "PDF");
        ArquivoDoModeloDeDocumento docx = Iniciar(modelo, "DOCX");
        Confirmar(modelo, pdf);
        Confirmar(modelo, docx);
        modelo.Ativar(Clock);
        modelo.Retirar(pdf, Clock).IsSuccess.Should().BeTrue();
        modelo.IniciarEnvio("PDF", "novo", Clock, TimeSpan.Zero).IsSuccess.Should().BeTrue();
        modelo.Retirar(docx, Clock).IsFailure.Should().BeTrue();
        (pdf.RetiradoEm!.Value.Ticks % 10).Should().Be(0);
    }

    [Fact]
    public void Alterar_AtivoComCamposInvalidos_AcumulaRecusaDoTipoDepoisDosCampos()
    {
        ModeloDeDocumento modelo = Criar();
        Confirmar(modelo, Iniciar(modelo, "PDF"));
        modelo.Ativar(Clock);
        Result resultado = modelo.Alterar(new(new string('a', 201), new string('b', 1001), Guid.NewGuid()));
        resultado.Errors.Select(e => e.Error.Code).Should().Equal(
            ModeloDeDocumentoDoCadastroErrorCodes.NomeTamanho,
            ModeloDeDocumentoDoCadastroErrorCodes.DescricaoTamanho,
            ModeloDeDocumentoDoCadastroErrorCodes.TipoDeModeloAtivoNaoMuda);
        modelo.Nome.Should().Be("Modelo");
    }

    [Fact]
    public void Confirmar_ArquivoJaConfirmadoOuRetirado_RecusaTransicao()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = Iniciar(modelo, "ODS");
        modelo.Retirar(arquivo, Clock).IsFailure.Should().BeTrue();
        Confirmar(modelo, arquivo);
        modelo.PrepararConfirmacao(arquivo).IsFailure.Should().BeTrue();
        modelo.Retirar(arquivo, Clock);
        modelo.EnviarParaVerificacao(arquivo, "etag").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void ChaveNoAcervoPublico_ArquivoConfirmado_UsaModeloArquivoHashEFormato()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = Iniciar(modelo, "PDF");
        Confirmar(modelo, arquivo);
        string chave = $"configuracao/modelos-documento/{modelo.Id:D}/arquivos/{arquivo.Id:D}/{arquivo.HashSha256}.pdf";
        arquivo.ChaveNoAcervoPublico.Should().Be(chave);
    }

    [Fact]
    public void Ativar_ComArquivosConfirmadosEPendente_SolicitaCopiaDosConfirmados()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento copiado = Iniciar(modelo, "PDF");
        ArquivoDoModeloDeDocumento faltante = Iniciar(modelo, "DOCX");
        Confirmar(modelo, copiado);
        Confirmar(modelo, faltante);
        Iniciar(modelo, "ODS");
        modelo.Ativar(Clock).IsSuccess.Should().BeTrue();
        CopiaDoArquivoDoModeloSolicitadaEvent[] eventos = modelo.DomainEvents.Cast<CopiaDoArquivoDoModeloSolicitadaEvent>().ToArray();
        eventos.Should().HaveCount(2);
        eventos.Select(e => e.ModeloId).Should().OnlyContain(id => id == modelo.Id);
        eventos.Select(e => e.ArquivoId).Should().BeEquivalentTo([copiado.Id, faltante.Id]);
    }

    [Fact]
    public void Ativar_ModeloJaAtivo_NaoSolicitaOutraCopia()
    {
        ModeloDeDocumento modelo = Criar();
        Confirmar(modelo, Iniciar(modelo, "PDF"));
        modelo.Ativar(Clock);
        modelo.ClearDomainEvents();
        modelo.Ativar(Clock).IsSuccess.Should().BeTrue();
        modelo.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Confirmar_ArquivoEnviado_GravaAChaveDaCopiaNoMesmoPasso()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = Iniciar(modelo, "PDF");
        arquivo.ObjectKeyConfirmado.Should().BeNull();
        Confirmar(modelo, arquivo);
        arquivo.Situacao.Should().Be(SituacaoDoArquivoDoModelo.Confirmado);
        arquivo.ObjectKeyConfirmado.Should().NotBeNullOrWhiteSpace().And.Be(arquivo.ChaveDefinitivaPrevista);
    }

    [Fact]
    public void RegistrarResultadoDaVerificacao_ModeloAtivo_GeraEventoSomenteNoSucesso()
    {
        ModeloDeDocumento modelo = Criar();
        Confirmar(modelo, Iniciar(modelo, "PDF"));
        modelo.Ativar(Clock);
        modelo.ClearDomainEvents();
        ArquivoDoModeloDeDocumento arquivo = Iniciar(modelo, "DOCX");
        Confirmar(modelo, arquivo);
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 1, new string('a', 64), Clock.GetUtcNow(), arquivo.ChaveDefinitivaPrevista).Should().BeFalse();
        CopiaDoArquivoDoModeloSolicitadaEvent evento = modelo.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CopiaDoArquivoDoModeloSolicitadaEvent>().Subject;
        evento.ModeloId.Should().Be(modelo.Id);
        evento.ArquivoId.Should().Be(arquivo.Id);
    }

    [Fact]
    public void InativarERetirar_OperacoesBemSucedidas_NaoGeramEventos()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = Iniciar(modelo, "PDF");
        Confirmar(modelo, arquivo);
        modelo.Ativar(Clock);
        modelo.ClearDomainEvents();
        modelo.Inativar();
        modelo.Retirar(arquivo, Clock).IsSuccess.Should().BeTrue();
        modelo.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void SolicitarCopiaDosArquivosPendentes_ModeloAtivo_SolicitaSomenteConfirmadosSemCopia()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento primeiro = Iniciar(modelo, "PDF");
        ArquivoDoModeloDeDocumento segundo = Iniciar(modelo, "DOCX");
        ArquivoDoModeloDeDocumento retirado = Iniciar(modelo, "ODT");
        foreach (ArquivoDoModeloDeDocumento arquivo in new[] { primeiro, segundo, retirado }) Confirmar(modelo, arquivo);
        Iniciar(modelo, "ODS");
        modelo.Ativar(Clock);
        modelo.Retirar(retirado, Clock);
        modelo.ClearDomainEvents();

        modelo.SolicitarCopiaDosArquivosPendentes(Clock);

        modelo.DomainEvents.Cast<CopiaDoArquivoDoModeloSolicitadaEvent>().Select(e => e.ArquivoId)
            .Should().BeEquivalentTo([primeiro.Id, segundo.Id]);
    }

    [Fact]
    public void SolicitarCopiaDosArquivosPendentes_ModeloInativo_NaoGeraEvento()
    {
        ModeloDeDocumento modelo = Criar();
        Confirmar(modelo, Iniciar(modelo, "PDF"));
        modelo.SolicitarCopiaDosArquivosPendentes(Clock);
        modelo.DomainEvents.Should().BeEmpty();
    }

    private static ModeloDeDocumento Criar() => ModeloDeDocumento.Cadastrar(new("Modelo", null, Tipo)).Value!;
    private static ArquivoDoModeloDeDocumento Iniciar(ModeloDeDocumento modelo, string formato) => modelo.IniciarEnvio(formato, "modelo", Clock, TimeSpan.Zero).Value!;
    private static void Confirmar(ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo)
    {
        modelo.EnviarParaVerificacao(arquivo, "etag").IsSuccess.Should().BeTrue();
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 1, new string('a', 64), Clock.GetUtcNow(), arquivo.ChaveDefinitivaPrevista).Should().BeTrue();
    }

}
