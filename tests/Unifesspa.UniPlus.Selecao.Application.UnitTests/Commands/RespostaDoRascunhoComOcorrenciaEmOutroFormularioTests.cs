namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using NSubstitute;

using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class RespostaDoRascunhoComOcorrenciaEmOutroFormularioTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Responder_OcorrenciaNaCorrecaoDeOutroFormulario_ConcordaComInicioDoEnvio(bool documentoEnviado)
    {
        CenarioDeOcorrenciaEntreFormularios cenario = new();
        cenario.Preparar(documentoEnviado);
        PedidoDoRascunho pedido = new(cenario.Inscricao, await cenario.Documentos.ContextoAsync(),
            new EnvioDasRespostas(DivulgacaoDeTeste.DentroDoPeriodo, TimeZoneInfo.Utc),
            CorpoDoRascunho.De(new InscricaoRequest(null, null, null, null)).Value!)
        { Correcoes = cenario.Correcoes };
        RespostaDoRascunho resposta = new(new VisaoDaInscricaoDoCandidato(cenario.Documentos.Correcoes, new DocumentosEnviadosDaInscricao(cenario.Documentos.Documentos, cenario.Documentos.Correcoes,
            cenario.Documentos.ResolverPermissao()), Substitute.For<IEnviosDeFormulario>()), new PreparacaoDaAvaliacaoDaInscricao(Substitute.For<IConferenciaEnderecoGeo>()), DivulgacaoDeTeste.Enderecos());
        await cenario.ConferirAsync(await resposta.ResponderAsync(pedido, CancellationToken.None), documentoEnviado);
    }
}
