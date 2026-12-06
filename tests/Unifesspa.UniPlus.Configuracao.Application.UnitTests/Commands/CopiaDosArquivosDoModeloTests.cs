namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Application.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Application.Persistence;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento;
using Unifesspa.UniPlus.Configuracao.Domain.ModelosDeDocumento.Eventos;

public sealed class CopiaDosArquivosDoModeloTests
{
    private readonly IModeloDeDocumentoRepository _modelos = Substitute.For<IModeloDeDocumentoRepository>();
    private readonly IAcervoDosModelos _acervo = Substitute.For<IAcervoDosModelos>();
    private readonly TimeProvider _clock = Substitute.For<TimeProvider>();

    [Fact]
    public async Task Handle_ModeloInativo_NaoCopia()
    {
        ModeloDeDocumento modelo = Criar();
        _modelos.ObterPorIdParaLeituraAsync(modelo.Id, default).Returns(modelo);
        await CopiaDosArquivosDoModeloHandler.Handle(new ModeloDeDocumentoAtivadoEvent(modelo.Id, _clock.GetUtcNow()), _modelos, _acervo, _clock, default);
        await _acervo.DidNotReceiveWithAnyArgs().CopiarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_ModeloAtivo_CopiaConfirmadosEMarca()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", _clock, TimeSpan.FromMinutes(1)).Value!;
        modelo.RegistrarConfirmacao(arquivo, 1, "hash", _clock);
        ArquivoDoModeloDeDocumento pendente = modelo.IniciarEnvio("DOCX", "modelo", _clock, TimeSpan.FromMinutes(1)).Value!;
        modelo.Ativar(_clock);
        _modelos.ObterPorIdParaLeituraAsync(modelo.Id, default).Returns(modelo);
        await CopiaDosArquivosDoModeloHandler.Handle(new ModeloDeDocumentoAtivadoEvent(modelo.Id, _clock.GetUtcNow()), _modelos, _acervo, _clock, default);
        await _acervo.Received(1).CopiarAsync(arquivo, default);
        await _modelos.Received(1).MarcarCopiadoAoAcervoAsync(arquivo.Id, _clock.GetUtcNow(), default);
        await _acervo.DidNotReceive().CopiarAsync(pendente, default);
        await _modelos.DidNotReceive().MarcarCopiadoAoAcervoAsync(pendente.Id, Arg.Any<DateTimeOffset>(), default);
    }

    [Fact]
    public async Task Handle_FalhaAoMarcar_ReentregaACopia()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio("PDF", "modelo", _clock, TimeSpan.FromMinutes(1)).Value!;
        modelo.RegistrarConfirmacao(arquivo, 1, "hash", _clock);
        modelo.Ativar(_clock);
        _modelos.ObterPorIdParaLeituraAsync(modelo.Id, default).Returns(modelo);
        _modelos.MarcarCopiadoAoAcervoAsync(arquivo.Id, _clock.GetUtcNow(), default)
            .Returns(Task.FromException(new InvalidOperationException()), Task.CompletedTask);
        ModeloDeDocumentoAtivadoEvent evento = new(modelo.Id, _clock.GetUtcNow());
        Func<Task> executar = () => CopiaDosArquivosDoModeloHandler.Handle(evento, _modelos, _acervo, _clock, default);
        await executar.Should().ThrowAsync<InvalidOperationException>();
        await executar();
        await _acervo.Received(2).CopiarAsync(arquivo, default);
    }

    [Fact]
    public async Task Handle_ArquivoJaMarcado_CopiaApenasOQueFaltaMesmoNaReentrega()
    {
        ModeloDeDocumento modelo = Criar();
        ArquivoDoModeloDeDocumento copiado = Confirmar(modelo, "PDF");
        ArquivoDoModeloDeDocumento faltante = Confirmar(modelo, "DOCX");
        modelo.Ativar(_clock);
        using ContextoDeTeste contexto = new();
        contexto.Entry(copiado).Property(a => a.CopiadoAoAcervoEm).CurrentValue = _clock.GetUtcNow();
        _modelos.ObterPorIdParaLeituraAsync(modelo.Id, default).Returns(modelo);
        ModeloDeDocumentoAtivadoEvent evento = new(modelo.Id, _clock.GetUtcNow());
        await CopiaDosArquivosDoModeloHandler.Handle(evento, _modelos, _acervo, _clock, default);
        contexto.Entry(faltante).Property(a => a.CopiadoAoAcervoEm).CurrentValue = _clock.GetUtcNow();
        await CopiaDosArquivosDoModeloHandler.Handle(evento, _modelos, _acervo, _clock, default);
        await _acervo.Received(1).CopiarAsync(faltante, default);
        await _acervo.DidNotReceive().CopiarAsync(copiado, default);
    }

    private ArquivoDoModeloDeDocumento Confirmar(ModeloDeDocumento modelo, string formato)
    {
        ArquivoDoModeloDeDocumento arquivo = modelo.IniciarEnvio(formato, "modelo", _clock, TimeSpan.FromMinutes(1)).Value!;
        modelo.RegistrarConfirmacao(arquivo, 1, "hash", _clock);
        return arquivo;
    }

    private sealed class ContextoDeTeste : DbContext
    {
        protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.Entity<ArquivoDoModeloDeDocumento>();
        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) => optionsBuilder.UseNpgsql("Host=localhost;Database=teste");
    }

    private static ModeloDeDocumento Criar() => ModeloDeDocumento.Cadastrar(new("Modelo", null, Guid.NewGuid())).Value!;
}
