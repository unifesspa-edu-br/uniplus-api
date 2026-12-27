namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class CenarioDaConsultaDaOcorrencia
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly IChamadasPublicadasReader _chamadas = Substitute.For<IChamadasPublicadasReader>();
    private readonly Guid _origemDaFase = Guid.CreateVersion7();
    private readonly IdentidadeDoItemDoEdital _item;
    internal CenarioDoAcessoAsPublicacoes Acesso => _cenario.Acesso;
    internal Guid ChamadaId { get; } = Guid.NewGuid();
    internal Guid BancaId { get; } = Guid.NewGuid();
    internal ProdutoDaFase Produto { get; }

    internal CenarioDaConsultaDaOcorrencia()
    {
        Produto = CenarioDosProdutosPrevistos.Par().Preliminar;
        _cenario.Cronograma([CenarioDosProdutosPrevistos.FaseDeOrigem(_origemDaFase, "INSCRICAO", 1, Produto)]);
        _item = _cenario.ItensDoCronograma[Produto.Id];
        DateTimeOffset publicada = CenarioDosProdutosPrevistos.Agora.AddDays(-1);
        _chamadas.DoProcessoAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(
            [new ChamadaPublicadaView(ChamadaId, 1, "INSCRICAO", _cenario.VersaoPublicadaId, publicada, publicada, publicada, Excluida: false)]);
    }

    /// <summary>Uma versão nova do edital, vigente, em que o mesmo item tem outro identificador.</summary>
    internal void Retificar() => _cenario.Cronograma(
        [CenarioDosProdutosPrevistos.FaseDeOrigem(_origemDaFase, "INSCRICAO", 1, CenarioDosProdutosPrevistos.Par().Preliminar)]);

    internal AtoDoProcesso Publicar(Guid? banca, Guid? corrigido = null, int ciclo = 1, Guid? antecessora = null, bool comContexto = true)
    {
        PublicacaoDoItemDoEdital? publicacao = corrigido is null
            ? PublicacaoDoItemDoEdital.Original(_item, ciclo, antecessora, comContexto ? new(ChamadaId, Guid.NewGuid(), banca) : null) : null;
        return _cenario.Publicar(CenarioDosProdutosPrevistos.Materia, null, corrigido, publicacao: publicacao);
    }

    /// <summary>A banca que a unidade cadastra ao lado da que publica.</summary>
    internal Guid Cadastrar()
    {
        Guid cadastrada = Guid.CreateVersion7();
        _cenario.Processos.ListarBancasNoCadastroDaUnidadeAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>())
            .Returns([new BancaNoCadastroDaUnidade(cadastrada, BancaId, null)]);
        return cadastrada;
    }

    internal void AdicionarVersaoIlegivel()
    {
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(_cenario.ProcessoId,
            new DocumentoCongelado([1], "ilegivel", "canonical-json/sha256@v1", new string('a', 64)),
            Guid.NewGuid(), "conta", CenarioDosProdutosPrevistos.Agora);
        _cenario.Processos.ObterVersoesAsync(_cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns([versao]);
    }

    internal void ConfigurarPublicacao(Guid? banca, int ciclo, params AtoDoProcesso[] publicacao) =>
        _cenario.Atos.ListarPublicacaoDaOcorrenciaAsync(_cenario.ProcessoId, _item,
            ChamadaId, banca, ciclo, CancellationToken.None).Returns(publicacao);

    internal async Task ConferirLeiturasNaoRealizadasAsync()
    {
        await _cenario.Processos.DidNotReceiveWithAnyArgs().ObterVersoesAsync(default, default);
        await _cenario.Atos.DidNotReceiveWithAnyArgs().ListarDoProcessoAsync(default, default);
    }

    internal AtoDoProcessoDto Mapear(AtoDoProcesso ato) => Unifesspa.UniPlus.Selecao.Application.Mappings.AtoDoProcessoMapping.ToDto(
        ato, _cenario.DocumentosDoProcesso.ToDictionary(documento => documento.Id));

    /// <param name="banca">A banca que a consulta informa.</param>
    /// <param name="chamada">A chamada; a do cenário quando não informada.</param>
    /// <param name="ciclo">O ciclo do item.</param>
    /// <param name="publicaPor">A banca pela qual a publicação é procurada; a informada quando nula.</param>
    internal async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> Consultar(
        Guid? banca, Guid? chamada = null, int ciclo = 1, Guid? publicaPor = null)
    {
        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await Handler().Handle(
            new(_cenario.ProcessoId, Produto.Id, chamada ?? ChamadaId, banca, ciclo), Acesso.Servico(), CancellationToken.None);
        await _cenario.Atos.Received().ListarPublicacaoDaOcorrenciaAsync(_cenario.ProcessoId, _item,
            chamada ?? ChamadaId, publicaPor ?? banca, ciclo, CancellationToken.None);
        return resultado;
    }

    /// <summary>Consulta por uma chamada que o processo não publicou, e confere que nenhum ato foi lido.</summary>
    internal async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> ConsultarSemPublicacao(Guid chamada)
    {
        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await Handler().Handle(
            new(_cenario.ProcessoId, Produto.Id, chamada, BancaId, 1), Acesso.Servico(), CancellationToken.None);
        _cenario.Atos.ReceivedCalls().Should().BeEmpty();
        return resultado;
    }

    /// <summary>Consulta como quem o acesso recusa, e confere que nem os atos nem os documentos foram lidos.</summary>
    internal async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> ConsultarSemAlcance(Guid? produto = null)
    {
        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await Handler().Handle(
            new(_cenario.ProcessoId, produto ?? Produto.Id, ChamadaId, BancaId, 1), Acesso.Servico(), CancellationToken.None);
        _cenario.Atos.ReceivedCalls().Should().BeEmpty();
        _cenario.Documentos.ReceivedCalls().Should().BeEmpty();
        return resultado;
    }

    private ObterPublicacaoDaOcorrenciaQueryHandler Handler() => new(
        new(_chamadas, _cenario.Processos, _cenario.Codecs, new RelogioFixo(CenarioDosProdutosPrevistos.Agora)),
        _cenario.Atos, _cenario.Documentos, _cenario.Certames, _cenario.Processos);
}
