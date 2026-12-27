namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Npgsql;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Events;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O recurso só avisa que há o que julgar quando uma versão nova foi gravada.</summary>
public sealed class EventoDoRecursoApresentadoTests
{
    private const string OutroTexto = "Peço também a revisão do peso da prova de matemática.";

    private readonly CenarioDoRecurso _cenario = new();

    [Fact(DisplayName = "A apresentação gravada publica o recurso, com o instante da versão")]
    public async Task Apresentar_Gravado_Publica()
    {
        await _cenario.Apresentar(CenarioDoRecurso.Pedido());

        await ConferirPublicadoAsync();
    }

    [Fact(DisplayName = "A alteração gravada publica o mesmo recurso, porque pode trazer outra decisão contestada")]
    public async Task Alterar_Gravado_Publica()
    {
        await _cenario.Apresentar(CenarioDoRecurso.Pedido());
        _cenario.Relogio.Advance(TimeSpan.FromMinutes(5));

        await _cenario.Alterar(CenarioDoRecurso.Pedido(OutroTexto), "\"1\"");

        await ConferirPublicadoAsync();
    }

    [Fact(DisplayName = "O recurso que já tinha documento enviado publica o identificador que o documento guarda")]
    public async Task Apresentar_ComDocumentoAnterior_PublicaOIdentificadorDoDocumento()
    {
        CenarioDosDocumentosDoRecurso comDocumento = new();
        await comDocumento.EmVerificacao();

        await comDocumento.Recurso.Apresentar(CenarioDoRecurso.Pedido());

        comDocumento.Recurso.EventosDoUltimoEnvio.Should().ContainSingle().Which.Should().BeOfType<RecursoApresentadoEvent>()
            .Which.RecursoId.Should().Be(comDocumento.Documentos.Documentos.Should().ContainSingle().Which.RecursoId!.Value);
    }

    [Fact(DisplayName = "O reenvio do mesmo conteúdo, na apresentação ou na alteração, não publica")]
    public async Task ReenvioIgual_NaoPublica()
    {
        await _cenario.Apresentar(CenarioDoRecurso.Pedido());

        (await _cenario.Apresentar(CenarioDoRecurso.Pedido())).IsSuccess.Should().BeTrue();
        _cenario.EventosDoUltimoEnvio.Should().BeEmpty();
        (await _cenario.Alterar(CenarioDoRecurso.Pedido(), "\"1\"")).IsSuccess.Should().BeTrue();
        _cenario.EventosDoUltimoEnvio.Should().BeEmpty();
    }

    [Fact(DisplayName = "O envio recusado, na apresentação ou na alteração, não publica")]
    public async Task EnvioRecusado_NaoPublica()
    {
        (await _cenario.Apresentar(CenarioDoRecurso.Pedido(texto: null))).IsFailure.Should().BeTrue();
        _cenario.EventosDoUltimoEnvio.Should().BeEmpty();
        await _cenario.Apresentar(CenarioDoRecurso.Pedido());

        (await _cenario.Alterar(CenarioDoRecurso.Pedido(OutroTexto), etag: null)).IsFailure.Should().BeTrue();

        _cenario.EventosDoUltimoEnvio.Should().BeEmpty();
    }

    [Fact(DisplayName = "O envio que perde para outro gravado ao mesmo tempo não publica")]
    public async Task ConflitoComOutroEnvio_NaoPublica()
    {
        PostgresException chaveRepetida = new("erro", "ERROR", "ERROR", PostgresErrorCodes.UniqueViolation, constraintName: IRecursosApresentados.ChaveDaInscricaoNoPrazo);
        _cenario.UnidadeDeTrabalho.SalvarAlteracoesAsync(Arg.Any<CancellationToken>()).Returns<int>(_ => throw new DbUpdateException("erro", chaveRepetida));

        (await _cenario.Apresentar(CenarioDoRecurso.Pedido())).Errors.Should().ContainSingle()
            .Which.Error.Code.Should().Be(RecursoErrorCodes.ConflitoDeConcorrencia);

        _cenario.EventosDoUltimoEnvio.Should().BeEmpty();
    }

    private async Task ConferirPublicadoAsync()
    {
        RecursoApresentado? gravado = await _cenario.Recursos.ObterAsync(_cenario.Inscricao.Id, _cenario.Prazo.Id);
        Assert.NotNull(gravado);
        RecursoApresentadoEvent evento = _cenario.EventosDoUltimoEnvio.Should().ContainSingle().Which.Should().BeOfType<RecursoApresentadoEvent>().Subject;

        (evento.ProcessoSeletivoId, evento.RecursoId, evento.OccurredOn)
            .Should().Be((CenarioDoRecurso.ProcessoId, gravado.Id, _cenario.Relogio.GetUtcNow()));
    }
}
