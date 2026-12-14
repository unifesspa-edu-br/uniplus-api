namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class CargaDeArquivosNasLeiturasDaInscricaoTests
{
    private readonly CenarioDosDocumentosDaInscricaoDeTeste _cenario = new();

    [Fact]
    public async Task LeituraDaInscricao_CarregaArquivosUmaVez()
    {
        Inscricao inscricao = _cenario.Rascunho();
        Result<InscricaoDto> resultado = await Fluxo().ObterAsync(new ObterInscricaoQuery(_cenario.ProcessoId), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await ConferirCarga(inscricao);
    }

    [Fact]
    public async Task LeituraDaInscricao_EnviadaSemArquivoAlterado_InformaPrazo()
    {
        Inscricao inscricao = _cenario.ComFormularioEnviado();
        Result<InscricaoDto> resultado = await Fluxo().Leitura.LerAsync(inscricao, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.PrazoDaCorrecao!.Aberto.Should().BeTrue();
        resultado.Value.AlteracaoNaoEnviada.Should().BeNull();
    }

    [Fact]
    public async Task ConsultaDaAvaliacao_CarregaArquivosUmaVez()
    {
        Inscricao inscricao = _cenario.Rascunho();
        Result<AvaliacaoDaInscricaoDto> resultado = await Fluxo().AvaliarAsync(
            new AvaliarInscricaoQuery(_cenario.ProcessoId, new AvaliacaoDaInscricaoRequest()), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await ConferirCarga(inscricao);
    }

    [Fact]
    public async Task RespostaDoRascunho_CarregaArquivosUmaVez()
    {
        Inscricao inscricao = _cenario.Rascunho();
        PedidoDoRascunho pedido = await PrepararPedido(inscricao);
        RespostaDoRascunho resposta = new(new VisaoDaInscricaoDoCandidato(_cenario.Correcoes, new DocumentosEnviadosDaInscricao(_cenario.Documentos, _cenario.Correcoes, _cenario.ResolverPermissao()), Substitute.For<IEnviosDeFormulario>()),
            new PreparacaoDaAvaliacaoDaInscricao(Substitute.For<IConferenciaEnderecoGeo>()), DivulgacaoDeTeste.Enderecos());
        Result<InscricaoDto> resultado = await resposta.ResponderAsync(pedido, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        await ConferirCarga(inscricao);
    }

    private async Task<PedidoDoRascunho> PrepararPedido(Inscricao inscricao)
    {
        Result<ContextoDaVersaoFixada> contexto = await new ContextoDaVersaoFixadaResolver(_cenario.Processos, _cenario.Codecs)
            .ResolverAsync(_cenario.VersaoId, _cenario.ProcessoId, null, null, CancellationToken.None);
        contexto.IsSuccess.Should().BeTrue();
        return new PedidoDoRascunho(inscricao, contexto.Value!, new EnvioDasRespostas(DivulgacaoDeTeste.DentroDoPeriodo, TimeZoneInfo.Utc),
            CorpoDoRascunho.De(new InscricaoRequest(null, null, null, null)).Value!);
    }

    private FluxoDaInscricaoDeTeste Fluxo() => new()
    {
        Consultas = _cenario.Consultas,
        Processos = _cenario.Processos,
        Codecs = _cenario.Codecs,
        Documentos = _cenario.Documentos,
        Correcoes = _cenario.Correcoes,
        Usuario = _cenario.Usuario(),
        Certames = DivulgacaoDeTeste.Certame(_cenario.ProcessoId),
    };

    private async Task ConferirCarga(Inscricao inscricao) =>
        await _cenario.Documentos.Received(1).ListarArquivosDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>());
}
