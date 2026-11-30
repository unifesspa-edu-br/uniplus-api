namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.CenarioDeInscricaoPublicada;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.ProcessosDeInscricaoDeTeste;
using static Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes.PublicacaoDoProcessoDeTeste;

[Trait("Category", "Integration")]
[Collection(InscricaoSobreProcessoPublicadoColecao.Nome)]
public sealed class RespostaDeEscolhaOcultaNoEnvioTests
{
    private readonly CenarioDeInscricaoPublicada _cenario;

    public RespostaDeEscolhaOcultaNoEnvioTests(InscricaoDbFixture fixture) => _cenario = new CenarioDeInscricaoPublicada(fixture);

    [Fact]
    public async Task Envio_RecursoOcultoComValoresInvalidos_Aceita()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(Envio_RecursoOcultoComValoresInvalidos_Aceita));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        InscricaoRequest pedido = PedidoDeEnvio(processo, new Dictionary<string, JsonElement>
        {
            ["PRECISA_ATENDIMENTO"] = JsonSerializer.SerializeToElement(false),
            [AtendimentoEspecializado.DadoRecursoAcessibilidade] = JsonSerializer.SerializeToElement(new[] { "INTERPRETE_LIBRAS", "INTERPRETE_LIBRAS" }),
        });

        Result<ReciboDaInscricaoDto> resultado = await _cenario.EnviarAsync(db, processoId, pedido, etag, "00000907");

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message ?? string.Join("; ", resultado.Errors.Select(static e => $"{e.Field}: {e.Error.Code}")));
        resultado.Errors.Should().BeEmpty();
    }

    [Fact]
    public async Task Envio_RespostaInvalidaGuardadaOcultaQueFicaVisivel_Recusa()
    {
        await using UniPlusDbContext db = _cenario.CriarDbContext();
        ProcessoSeletivo processo = Processo(nameof(Envio_RespostaInvalidaGuardadaOcultaQueFicaVisivel_Recusa));
        (Guid processoId, _) = await PublicarEDivulgarAsync(db, processo);
        string etag = await _cenario.IniciarComoFernandaAsync(db, processoId);
        InscricaoRequest oculto = PedidoDeEnvio(processo, RespostasOcultas());
        Result<InscricaoDto> salvo = await _cenario.SalvarAsync(db, processoId, oculto, etag);
        salvo.IsSuccess.Should().BeTrue();
        InscricaoRequest visivel = PedidoDeEnvio(processo, new Dictionary<string, JsonElement>
        {
            ["PRECISA_ATENDIMENTO"] = JsonSerializer.SerializeToElement(true),
        });
        Result<ReciboDaInscricaoDto> envio = await _cenario.EnviarAsync(db, processoId, visivel, salvo.Value!.ETag, "00000909");
        envio.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal((AtendimentoEspecializado.DadoRecursoAcessibilidade + "[1]", InscricaoErrorCodes.ValorRepetido));
    }

    private static Dictionary<string, JsonElement> RespostasOcultas() => new()
    {
        ["PRECISA_ATENDIMENTO"] = JsonSerializer.SerializeToElement(false),
        [AtendimentoEspecializado.DadoRecursoAcessibilidade] = JsonSerializer.SerializeToElement(new[] { "SALA_AMAMENTACAO", "SALA_AMAMENTACAO" }),
    };

    private static ProcessoSeletivo Processo(string nome)
    {
        DadoColetado controle = DadoColetadoDeTeste.Coletando("PRECISA_ATENDIMENTO", 1)
            .ComRotulo("Você precisa de atendimento especializado?")
            .ComClassificacao("SENSIVEL")
            .Construir();
        DadoColetado recurso = DadoColetadoDeTeste.Coletando(AtendimentoEspecializado.DadoRecursoAcessibilidade, 2)
            .ComRotulo("De qual recurso de acessibilidade você vai precisar?")
            .DoTipo(TipoDeCampo.EscolhaMultipla)
            .ComClassificacao("SENSIVEL")
            .ExibidoQuando(ExibicaoDeTeste.Quando("PRECISA_ATENDIMENTO", Operador.Igual, true))
            .Construir();
        AtendimentoEspecializado atendimento = AtendimentoEspecializado.Criar([], [
            RecursoOfertado.Criar(Guid.CreateVersion7(), "SALA_AMAMENTACAO", "Sala para amamentação"),
            RecursoOfertado.Criar(Guid.CreateVersion7(), "LEDOR", "Ledor")], []).Value!;
        return NovoProcessoDeInscricao(nome, atendimento, [controle, recurso]);
    }
}
