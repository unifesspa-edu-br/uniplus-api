namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.ResultadoDaChamada;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ResultadoDaChamada;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ListaNaConferenciaDoResultadoPreliminarTests
{
    private readonly CenarioDaPublicacaoDoResultadoDaChamada _cenario = new();

    [Fact]
    public async Task Obter_SemListaPedida_DevolveListaNula()
    {
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(_cenario.PublicarVersao());

        ConferenciaDoResultadoPreliminarDto conferencia = await ConferenciaAsync(chamada);

        conferencia.Lista.Should().BeNull();
        await _cenario.Chamadas.Documentos.Received(1).ObterUltimoDaChamadaAsync(
            _cenario.ProcessoId, chamada.ChamadaId, Chave(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Obter_ComListaPedida_TrazOUltimoDocumentoComColunas()
    {
        VersaoConfiguracao versao = _cenario.PublicarVersao();
        ChamadaPublicadaView chamada = _cenario.Chamadas.Chamar(versao);
        DocumentoDoResultado documento = PrepararLista(versao, chamada);

        ConferenciaDoResultadoPreliminarDto conferencia = await ConferenciaAsync(chamada);

        conferencia.Lista.Should().NotBeNull();
        conferencia.Lista!.Id.Should().Be(documento.Id);
        conferencia.Lista.Situacao.Codigo.Should().Be(SituacaoDoDocumentoDoResultado.Pronto.Codigo());
        conferencia.Lista.Arquivos.Should().HaveCount(2);
        conferencia.Lista.Arquivos[0].Colunas!.Select(static coluna => coluna.Cabecalho)
            .Should().Equal("Número de inscrição", "Análise documental", "Motivo");
        conferencia.Lista.Arquivos[1].Colunas!.Select(static coluna => coluna.Cabecalho)
            .Should().Equal("Curso", "Número de inscrição", "Análise documental", "Motivo");
    }

    private DocumentoDoResultado PrepararLista(VersaoConfiguracao versao, ChamadaPublicadaView chamada)
    {
        DocumentoDoResultado documento = Pedir(versao, chamada);
        Concluir(documento);
        _cenario.Chamadas.Documentos.ObterUltimoDaChamadaAsync(_cenario.ProcessoId, chamada.ChamadaId, Chave(), Arg.Any<CancellationToken>())
            .Returns(documento);
        ResponderArquivos();
        return documento;
    }

    private DocumentoDoResultado Pedir(VersaoConfiguracao versao, ChamadaPublicadaView chamada) => DocumentoDoResultado.Pedir(
        OcorrenciaDoItemDoEdital.Criar(_cenario.ProcessoId, Chave(), 1), new ChamadaDeOrigem(chamada.ChamadaId), versao.Id,
        new string('a', 64), new("conta-ficticia", "Pessoa fictícia", _cenario.Chamadas.Agora), _cenario.Chamadas.Agora.AddHours(1),
        AssinantesDaEmissao.Criar([new AssinanteApto(1, "conta-ficticia", "Pessoa fictícia")]));

    private void Concluir(DocumentoDoResultado documento)
    {
        Guid inscricao = Guid.NewGuid();
        DocumentoAPublicar pdf = Gravado("lista.pdf", FormatoDeDocumento.Pdf);
        DocumentoAPublicar ods = Gravado("lista.ods", FormatoDeDocumento.Ods);
        documento.Concluir([new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, pdf, [inscricao]),
            new(AnexoDoResultado.ResultadoDaHabilitacao, 1, 1, ods, [inscricao])], _cenario.Chamadas.Agora);
        _cenario.Chamadas.Gravados.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(pedido => new[] { pdf, ods }.Where(arquivo => pedido.ArgAt<IReadOnlyCollection<Guid>>(1).Contains(arquivo.Id)).ToArray());
    }

    private void ResponderArquivos()
    {
        _cenario.Chamadas.Gravados.ListarAssinadosDosArquivosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DocumentoAPublicar>>([]));
        _cenario.Chamadas.Atos.ListarDocumentosJaUsadosAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>()));
    }

    private DocumentoAPublicar Gravado(string nome, FormatoDeDocumento formato)
    {
        DocumentoAPublicar arquivo = DocumentoAPublicar.IniciarGerado(_cenario.ProcessoId, nome, formato, _cenario.Chamadas.Agora.AddHours(1));
        arquivo.RegistrarGerado(100, new string('d', 64), _cenario.Chamadas.Agora);
        return arquivo;
    }

    private async Task<ConferenciaDoResultadoPreliminarDto> ConferenciaAsync(ChamadaPublicadaView chamada)
    {
        Result<ConferenciaDoResultadoPreliminarDto> resultado = await _cenario.Chamadas.Conferencia().ObterAsync(
            new(_cenario.ProcessoId, _cenario.Habilitacao.Id, chamada.ChamadaId, _cenario.ProdutoId), CancellationToken.None);
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private string Chave() => IdentidadeDoItemDoEdital.DaFase(_cenario.Habilitacao, _cenario.Habilitacao.Produtos.Single()).Chave;
}
