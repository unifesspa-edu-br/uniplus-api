namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed class CenarioDaConsultaDaOcorrencia
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();
    internal CenarioDoAcessoAsPublicacoes Acesso => _cenario.Acesso;
    internal Guid ChamadaId { get; } = Guid.NewGuid();
    internal Guid BancaId { get; } = Guid.NewGuid();
    internal ProdutoDaFase Produto { get; }

    internal CenarioDaConsultaDaOcorrencia()
    {
        Produto = CenarioDosProdutosPrevistos.Par().Preliminar;
        _cenario.Cronograma([CenarioDosProdutosPrevistos.Fase("INSCRICAO", 1, Produto)]);
    }

    internal AtoDoProcesso Publicar(Guid? banca, Guid? corrigido = null, int ciclo = 1, Guid? antecessora = null, bool comContexto = true)
    {
        PublicacaoDoItemDoEdital? publicacao = corrigido is null
            ? PublicacaoDoItemDoEdital.Original(_cenario.ItensDoCronograma[Produto.Id], ciclo, antecessora, comContexto ? new(ChamadaId, Guid.NewGuid(), banca) : null) : null;
        return _cenario.Publicar(CenarioDosProdutosPrevistos.Materia, null, corrigido, publicacao: publicacao);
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

    internal AtoDoProcessoDto Mapear(AtoDoProcesso ato) => Unifesspa.UniPlus.Selecao.Application.Mappings.AtoDoProcessoMapping.ToDto(
        ato, _cenario.DocumentosDoProcesso.ToDictionary(documento => documento.Id));

    internal async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> Consultar(Guid? banca, Guid? chamada = null, int ciclo = 1)
    {
        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await Handler().Handle(
            new(_cenario.ProcessoId, Produto.Id, chamada ?? ChamadaId, banca, ciclo), Acesso.Servico(), CancellationToken.None);
        await _cenario.Atos.Received().ListarPublicacaoDaOcorrenciaAsync(_cenario.ProcessoId, _cenario.ItensDoCronograma[Produto.Id],
            chamada ?? ChamadaId, banca, ciclo, CancellationToken.None);
        return resultado;
    }

    /// <summary>Consulta como quem o acesso recusa, e confere que nada da configuração nem dos atos foi lido.</summary>
    internal async Task<Result<IReadOnlyList<AtoDoProcessoDto>>> ConsultarSemAlcance(Guid? produto = null)
    {
        Result<IReadOnlyList<AtoDoProcessoDto>> resultado = await Handler().Handle(
            new(_cenario.ProcessoId, produto ?? Produto.Id, ChamadaId, BancaId, 1), Acesso.Servico(), CancellationToken.None);
        _cenario.Processos.ReceivedCalls().Should().BeEmpty();
        _cenario.Atos.ReceivedCalls().Should().BeEmpty();
        _cenario.Documentos.ReceivedCalls().Should().BeEmpty();
        return resultado;
    }

    private ObterPublicacaoDaOcorrenciaQueryHandler Handler() => new(new(_cenario.Processos, _cenario.Codecs),
        _cenario.Atos, _cenario.Documentos, _cenario.Certames, new RelogioFixo(CenarioDosProdutosPrevistos.Agora));
}
