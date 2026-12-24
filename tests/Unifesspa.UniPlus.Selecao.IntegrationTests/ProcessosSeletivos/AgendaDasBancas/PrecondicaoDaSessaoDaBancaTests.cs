namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AgendaDasBancas;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

using Unifesspa.UniPlus.Infrastructure.Core.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.API.Contracts.Requests;
using Unifesspa.UniPlus.Selecao.API.Http;
using Unifesspa.UniPlus.Selecao.Domain.AgendaDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Errors;

/// <summary>O que a borda confere e traduz antes do comando: o <c>If-Match</c> e os participantes do pedido.</summary>
public sealed class PrecondicaoDaSessaoDaBancaTests
{
    [Theory(DisplayName = "O If-Match malformado é 400, e o ausente é 428")]
    [InlineData("3", StatusCodes.Status400BadRequest, "uniplus.selecao.precondicao_malformada")]
    [InlineData("*, \"3\"", StatusCodes.Status400BadRequest, "uniplus.selecao.precondicao_malformada")]
    [InlineData(null, StatusCodes.Status428PreconditionRequired, "uniplus.selecao.sessao_da_banca.precondicao_requerida")]
    public void Exigir_AusenteOuMalformado_Recusa(string? ifMatch, int status, string codigo)
    {
        Result<PrecondicaoIfMatch> precondicao = PrecondicaoDaSessaoDaBanca.Exigir(ifMatch);

        ObjectResult resposta = precondicao.ToActionResult(MapperDoModuloDeTeste.Criar()).Should().BeOfType<ObjectResult>().Subject;
        resposta.StatusCode.Should().Be(status);
        resposta.Value.Should().BeOfType<ProblemDetails>().Which.Extensions["code"].Should().Be(codigo);
    }

    [Fact]
    public void Exigir_ETagDaVersao_CasaSoComEssaVersao()
    {
        PrecondicaoIfMatch precondicao = PrecondicaoDaSessaoDaBanca.Exigir(SessaoAgendada.ETagDaVersao(3)).Value!;

        precondicao.Casa("\"3\"").Should().BeTrue();
        precondicao.Casa("\"4\"").Should().BeFalse();
    }

    [Fact(DisplayName = "O item nulo ou sem convocação fica no lugar dele, com o identificador vazio")]
    public void ParaOComando_ItemNuloOuSemConvocacao_MantemAPosicao()
    {
        Guid convocacao = Guid.CreateVersion7();
        Guid anterior = Guid.CreateVersion7();

        ParticipanteDaSessaoRequest.ParaOComando([null, new(null, anterior), new(convocacao, anterior), new(convocacao, null)])
            .Should().Equal(new ParticipantePedido(Guid.Empty, null), new(Guid.Empty, anterior), new(convocacao, anterior), new(convocacao, null));
        ParticipanteDaSessaoRequest.ParaOComando(null).Should().BeNull();
    }
}
