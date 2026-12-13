namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Inscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class RespostaDoRascunhoComCorrecaoTests
{
    [Fact]
    public async Task Responder_ArquivoDaCorrecao_IncluiArquivoNaResposta()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = cenario.ComFormularioEnviado();
        ArquivoDaApresentacao arquivo = PrepararArquivo(cenario, inscricao);
        PedidoDoRascunho pedido = await PedidoAsync(cenario, inscricao);
        RespostaDoRascunho resposta = new(new VisaoDaInscricaoDoCandidato(cenario.Correcoes, new DocumentosEnviadosDaInscricao(cenario.Documentos, cenario.Correcoes, cenario.ResolverPermissao()), Substitute.For<IEnviosDeFormulario>()),
            new PreparacaoDaAvaliacaoDaInscricao(Substitute.For<IConferenciaEnderecoGeo>()), DivulgacaoDeTeste.Enderecos());
        Result<InscricaoDto> resultado = await resposta.ResponderAsync(pedido, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        ArquivoDaApresentacaoDto projetado = resultado.Value!.Avaliacao.Documentos.Fases.SelectMany(f => f.Documentos)
            .Single(d => d.ExigenciaId == cenario.Laudo.Id).Arquivos.Should().ContainSingle().Subject;
        projetado.ArquivoId.Should().Be(arquivo.Id);
        projetado.DaCorrecaoPendente.Should().BeTrue();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Responder_EnviosDaInscricao_DevolveLista(bool correcao, bool temEnvio)
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = correcao ? cenario.ComFormularioEnviado() : cenario.Rascunho();
        IEnviosDeFormulario envios = Substitute.For<IEnviosDeFormulario>();
        EnvioDeFormulario envio = new("DADOS", "INSCRICAO", Guid.CreateVersion7(), DivulgacaoDeTeste.DentroDoPeriodo);
        envios.PorInscricaoAsync(inscricao.ProcessoSeletivoId, inscricao.Id, Arg.Any<CancellationToken>()).Returns(temEnvio ? [envio] : []);
        PedidoDoRascunho pedido = await PedidoAsync(cenario, inscricao);
        Result<InscricaoDto> resultado = await Resposta(cenario, envios).ResponderAsync(correcao ? pedido : pedido with { Correcoes = null }, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.FormulariosEnviados.Should().Equal(temEnvio ? [envio] : []);
        await envios.Received(1).PorInscricaoAsync(inscricao.ProcessoSeletivoId, inscricao.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Responder_FalhaNaConsultaDeEnvios_PropagaExcecao()
    {
        CenarioDosDocumentosDaInscricaoDeTeste cenario = new();
        Inscricao inscricao = cenario.ComFormularioEnviado();
        IEnviosDeFormulario envios = Substitute.For<IEnviosDeFormulario>();
        envios.PorInscricaoAsync(inscricao.ProcessoSeletivoId, inscricao.Id, Arg.Any<CancellationToken>())
            .Returns<Task<IReadOnlyList<EnvioDeFormulario>>>(_ => throw new InvalidOperationException("Falha na leitura"));
        PedidoDoRascunho pedido = await PedidoAsync(cenario, inscricao);
        Func<Task> responder = async () => await Resposta(cenario, envios).ResponderAsync(pedido, CancellationToken.None);
        await responder.Should().ThrowAsync<InvalidOperationException>();
    }

    private static RespostaDoRascunho Resposta(CenarioDosDocumentosDaInscricaoDeTeste cenario, IEnviosDeFormulario envios) =>
        new(new VisaoDaInscricaoDoCandidato(cenario.Correcoes, new DocumentosEnviadosDaInscricao(cenario.Documentos, cenario.Correcoes, cenario.ResolverPermissao()), envios),
            new PreparacaoDaAvaliacaoDaInscricao(Substitute.For<IConferenciaEnderecoGeo>()), DivulgacaoDeTeste.Enderecos());

    private static ArquivoDaApresentacao PrepararArquivo(CenarioDosDocumentosDaInscricaoDeTeste cenario, Inscricao inscricao)
    {
        ApresentacaoDaCorrecaoPendente documento = ApresentacaoDaCorrecaoPendente.Criar(Guid.NewGuid(), cenario.Laudo, null);
        ArquivoDaApresentacao arquivo = ArquivoDaApresentacao.IniciarPendente(DocumentoDoArquivo.DaCorrecaoPendente(documento.Id),
            inscricao.Id, cenario.Laudo, "application/pdf", 1024, DivulgacaoDeTeste.Relogio, TimeSpan.FromMinutes(15)).Value!;
        arquivo.Confirmar("etag", DivulgacaoDeTeste.Relogio).IsSuccess.Should().BeTrue();
        cenario.Documentos.ListarDocumentosDaCorrecaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([documento]);
        cenario.Documentos.ListarArquivosDaInscricaoAsync(inscricao.Id, Arg.Any<CancellationToken>()).Returns([arquivo]);
        return arquivo;
    }

    private static async Task<PedidoDoRascunho> PedidoAsync(CenarioDosDocumentosDaInscricaoDeTeste cenario, Inscricao inscricao)
    {
        Result<ContextoDaVersaoFixada> contexto = await new ContextoDaVersaoFixadaResolver(cenario.Processos, cenario.Codecs)
            .ResolverAsync(cenario.VersaoId, cenario.ProcessoId, null, null, CancellationToken.None);
        contexto.IsSuccess.Should().BeTrue();
        CorrecoesDaInscricao correcoes = await cenario.Correcoes.ObterDaInscricaoAsync(inscricao.Id);
        return new PedidoDoRascunho(inscricao, contexto.Value!, new EnvioDasRespostas(DivulgacaoDeTeste.DentroDoPeriodo, TimeZoneInfo.Utc),
            CorpoDoRascunho.De(new InscricaoRequest(null, null, null, null)).Value!)
        { Correcoes = correcoes };
    }
}
