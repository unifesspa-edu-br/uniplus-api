namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using NSubstitute;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class CenarioDaConsultaDaOcorrencia
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly IDocumentoAPublicarRepository _documentos = Substitute.For<IDocumentoAPublicarRepository>();
    private readonly DocumentoAPublicar _documento;
    internal Guid ChamadaId { get; } = Guid.NewGuid();
    internal Guid BancaId { get; } = Guid.NewGuid();
    internal ProdutoDaFase Produto { get; }

    internal CenarioDaConsultaDaOcorrencia()
    {
        Produto = CenarioDosProdutosPrevistos.Par().Preliminar;
        _cenario.Cronograma([CenarioDosProdutosPrevistos.Fase("INSCRICAO", 1, Produto)]);
        _documento = DocumentoAPublicar.IniciarPendente(_cenario.ProcessoId, FinalidadeDoDocumento.DocumentoDeAto,
            "lista.pdf", TiposDeMidiaDeArquivo.Pdf, TimeProvider.System, TimeSpan.FromMinutes(15)).Value!;
        _documentos.ListarDoProcessoAsync(_cenario.ProcessoId, Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>()).Returns([_documento]);
    }

    internal AtoDoProcesso Publicar(Guid? banca, Guid? corrigido = null, int ciclo = 1, Guid? antecessora = null, bool comContexto = true)
    {
        PublicacaoDoItemDoEdital? publicacao = corrigido is null
            ? PublicacaoDoItemDoEdital.Original(_cenario.ItensDoCronograma[Produto.Id], ciclo, antecessora, comContexto ? new(ChamadaId, Guid.NewGuid(), banca) : null) : null;
        AtoDoProcesso ato = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.NewGuid(), _cenario.ProcessoId,
            CenarioDosProdutosPrevistos.Materia, "Resultado", "1/2027", new DateOnly(2027, 1, 20), "Responsável", "uni", "processo",
            _documento.Id, [], PublicacaoDoItem: publicacao, AtoCorrigidoId: corrigido, MotivoDaCorrecao: corrigido is null ? null : "Correção"), CenarioDosProdutosPrevistos.Agora).Value!;
        _cenario.AtosDoProcesso.Add(ato);
        return ato;
    }

    internal void AdicionarVersaoIlegivel()
    {
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(_cenario.ProcessoId,
            new DocumentoCongelado([1], "ilegivel", "canonical-json/sha256@v1", new string('a', 64)),
            Guid.NewGuid(), "conta", CenarioDosProdutosPrevistos.Agora);
        _cenario.Processos.ObterVersoesAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([versao]);
    }

    internal void ConfigurarPublicacao(Guid? banca, int ciclo, params AtoDoProcesso[] publicacao) =>
        _cenario.Atos.ListarPublicacaoDaOcorrenciaAsync(_cenario.ProcessoId, _cenario.ItensDoCronograma[Produto.Id],
            ChamadaId, banca, ciclo, CancellationToken.None).Returns(publicacao);

    internal async Task ConferirLeiturasNaoRealizadasAsync()
    {
        await _cenario.Processos.DidNotReceiveWithAnyArgs().ObterVersoesAsync(default, default);
        await _cenario.Atos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default);
    }

    internal AtoDoProcessoDto Mapear(AtoDoProcesso ato) => Unifesspa.UniPlus.Selecao.Application.Mappings.AtoDoProcessoMapping.ToDto(ato, new Dictionary<Guid, DocumentoAPublicar> { [_documento.Id] = _documento });

    internal async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> Consultar(Guid? banca, Guid? chamada = null, int ciclo = 1)
    {
        LeituraDaPublicacaoDaOcorrencia leitura = new(new(_cenario.Processos, _cenario.Codecs),
            _cenario.Atos, _documentos, _cenario.Certames, new RelogioFixo(CenarioDosProdutosPrevistos.Agora));
        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await leitura.LerAsync(
            _cenario.ProcessoId, Produto.Id, chamada ?? ChamadaId, banca, ciclo, CancellationToken.None);
        await _cenario.Atos.Received().ListarPublicacaoDaOcorrenciaAsync(_cenario.ProcessoId, _cenario.ItensDoCronograma[Produto.Id],
            chamada ?? ChamadaId, banca, ciclo, CancellationToken.None);
        return resultado;
    }
}
