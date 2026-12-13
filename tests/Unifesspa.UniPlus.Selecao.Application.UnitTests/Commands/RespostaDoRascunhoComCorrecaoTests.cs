namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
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
        RespostaDoRascunho resposta = new(new DocumentosEnviadosDaInscricao(cenario.Documentos, cenario.Correcoes, cenario.ResolverPermissao()),
            new PreparacaoDaAvaliacaoDaInscricao(Substitute.For<IConferenciaEnderecoGeo>()), DivulgacaoDeTeste.Enderecos());
        Result<InscricaoDto> resultado = await resposta.ResponderAsync(pedido, CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        ArquivoDaApresentacaoDto projetado = resultado.Value!.Avaliacao.Documentos.Fases.SelectMany(f => f.Documentos)
            .Single(d => d.ExigenciaId == cenario.Laudo.Id).Arquivos.Should().ContainSingle().Subject;
        projetado.ArquivoId.Should().Be(arquivo.Id);
        projetado.DaCorrecaoPendente.Should().BeTrue();
    }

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
