namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;

public sealed class CopiaDoArquivoDoModeloTests
{
    private readonly IModeloDeDocumentoRepository _modelos = Substitute.For<IModeloDeDocumentoRepository>();
    private readonly IAcervoDosModelos _acervo = Substitute.For<IAcervoDosModelos>();
    private readonly TimeProvider _clock = Substitute.For<TimeProvider>();

    [Fact]
    public void Ativar_ComArquivoJaCopiado_SolicitaCopiaSomenteDoArquivoPendente()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento copiado = Confirmar(modelo, "PDF");
        ArquivoDoModeloDeDocumento faltante = Confirmar(modelo, "DOCX");
        using ContextoDeTeste contexto = new();
        contexto.Entry(copiado).Property(a => a.CopiadoAoAcervoEm).CurrentValue = _clock.GetUtcNow();
        modelo.Ativar(_clock);
        CopiaDoArquivoDoModeloSolicitadaEvent evento = modelo.DomainEvents.Should().ContainSingle().Which.Should().BeOfType<CopiaDoArquivoDoModeloSolicitadaEvent>().Subject;
        evento.ModeloId.Should().Be(modelo.Id);
        evento.ArquivoId.Should().Be(faltante.Id);
    }

    [Fact]
    public async Task Handle_ModeloInativo_NaoCopia()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = Confirmar(modelo, "PDF");
        Preparar(modelo);
        await Tratar(modelo, arquivo);
        await _acervo.DidNotReceiveWithAnyArgs().CopiarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ArquivoConfirmado_CopiaEMarcaApenasArquivoDoEvento()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = Confirmar(modelo, "PDF");
        Confirmar(modelo, "DOCX");
        modelo.Ativar(_clock);
        Preparar(modelo);
        await Tratar(modelo, arquivo);
        await _acervo.Received(1).CopiarAsync(arquivo, default);
        await _modelos.Received(1).MarcarCopiadoAoAcervoAsync(arquivo.Id, _clock.GetUtcNow(), default);
    }

    [Fact]
    public async Task Handle_ArquivoRetiradoOuInexistente_NaoCopia()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento retirado = Confirmar(modelo, "PDF");
        Confirmar(modelo, "DOCX");
        modelo.Ativar(_clock);
        modelo.Retirar(retirado, _clock);
        Preparar(modelo);
        await Tratar(modelo, retirado);
        await CopiaDoArquivoDoModeloHandler.Handle(new(modelo.Id, Guid.NewGuid(), _clock.GetUtcNow()), _modelos, _acervo, _clock, default);
        await _acervo.DidNotReceiveWithAnyArgs().CopiarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ArquivoJaCopiado_NaoCopia()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = Confirmar(modelo, "PDF");
        modelo.Ativar(_clock);
        using ContextoDeTeste contexto = new();
        contexto.Entry(arquivo).Property(a => a.CopiadoAoAcervoEm).CurrentValue = _clock.GetUtcNow();
        Preparar(modelo);
        await Tratar(modelo, arquivo);
        await _acervo.DidNotReceiveWithAnyArgs().CopiarAsync(default!, default);
        await _modelos.DidNotReceiveWithAnyArgs().MarcarCopiadoAoAcervoAsync(default, default, default);
    }

    [Fact]
    public async Task Handle_FalhaNaCopiaDeUmArquivo_OutroEventoCopiaEMarcaSeuArquivo()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento falho = Confirmar(modelo, "PDF");
        ArquivoDoModeloDeDocumento outro = Confirmar(modelo, "DOCX");
        modelo.Ativar(_clock);
        Preparar(modelo);
        _acervo.CopiarAsync(falho, default).Returns(Task.FromException(new InvalidOperationException()));
        Func<Task> tratarFalho = () => Tratar(modelo, falho);
        await tratarFalho.Should().ThrowAsync<InvalidOperationException>();
        await Tratar(modelo, outro);
        await _modelos.DidNotReceive().MarcarCopiadoAoAcervoAsync(falho.Id, Arg.Any<DateTimeOffset>(), default);
        await _acervo.Received(1).CopiarAsync(outro, default);
        await _modelos.Received(1).MarcarCopiadoAoAcervoAsync(outro.Id, _clock.GetUtcNow(), default);
    }

    [Fact]
    public async Task Handle_FalhaAoMarcar_ReentregaACopia()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = Confirmar(modelo, "PDF");
        modelo.Ativar(_clock);
        Preparar(modelo);
        _modelos.MarcarCopiadoAoAcervoAsync(arquivo.Id, _clock.GetUtcNow(), default)
            .Returns(Task.FromException(new InvalidOperationException()), Task.CompletedTask);
        Func<Task> executar = () => Tratar(modelo, arquivo);
        await executar.Should().ThrowAsync<InvalidOperationException>();
        await executar();
        await _acervo.Received(2).CopiarAsync(arquivo, default);
    }

    private void Preparar(ModeloDeDocumento modelo) => _modelos.ObterPorIdParaLeituraAsync(modelo.Id, default).Returns(modelo);
    private Task Tratar(ModeloDeDocumento modelo, ArquivoDoModeloDeDocumento arquivo) =>
        CopiaDoArquivoDoModeloHandler.Handle(new CopiaDoArquivoDoModeloSolicitadaEvent(modelo.Id, arquivo.Id, _clock.GetUtcNow()), _modelos, _acervo, _clock, default);

    private ArquivoDoModeloDeDocumento Confirmar(ModeloDeDocumento modelo, string formato)
    {
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio(formato, "modelo", _clock, TimeSpan.FromMinutes(1)).Value!;
        modelo.EnviarParaVerificacao(arquivo, "etag");
        modelo.RegistrarResultadoDaVerificacao(arquivo.Id, 1, new string('a', 64), _clock.GetUtcNow(), arquivo.ChaveDefinitivaPrevista);
        return arquivo;
    }

    private sealed class ContextoDeTeste : DbContext
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<ArquivoDoModeloDeDocumento>();
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseNpgsql("Host=localhost;Database=teste");
    }

    private static ModeloDeDocumento Criar() => ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
}
