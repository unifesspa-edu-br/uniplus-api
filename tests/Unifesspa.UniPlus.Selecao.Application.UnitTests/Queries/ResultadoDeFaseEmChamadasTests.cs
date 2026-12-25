namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>
/// O resultado de uma fase organizada em chamadas é de uma chamada: a consulta dos itens previstos e a publicação dizem que
/// falta indicá-la.
/// </summary>
public sealed class ResultadoDeFaseEmChamadasTests
{
    private const string FaseEmChamadas = "HABILITACAO";
    private const string Materia = CenarioDosProdutosPrevistos.Materia;

    private static readonly DateOnly FimDaCobertura = new(2027, 12, 31);

    private readonly CenarioDosProdutosPrevistos _consulta = new();
    private readonly CenarioDaPublicacaoDoProdutoDoEdital _publicacao = new();

    [Theory(DisplayName = "A consulta diz que o resultado de uma fase em chamadas espera a indicação da chamada")]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo)]
    public async Task Consultar_ResultadoDaFaseEmChamadas_PedeAChamada(PapelDaPublicacaoPrevista papel)
    {
        ProdutoDaFase resultado = ProdutoDaFase.Criar(Materia, papel);
        _consulta.Cronograma([CenarioDosProdutosPrevistos.Fase(FaseEmChamadas, 1, resultado)]);

        ConferirQuePedeAChamada(await _consulta.ItemDaFase(resultado.Id));
    }

    [Fact(DisplayName = "O resultado de uma etapa segue a fase que a contém")]
    public async Task Consultar_ResultadoDaEtapa_SegueAFase()
    {
        ProdutoDaEtapa emChamadas = ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
        _consulta.Cronograma(
            [CenarioDosProdutosPrevistos.Fase(FaseEmChamadas, 1)],
            [CenarioDosProdutosPrevistos.Etapa("Análise documental", FaseEmChamadas, emChamadas)]);

        ProdutosPrevistosDoProcessoDto resposta = (await _consulta.Consultar()).Value!;

        ConferirQuePedeAChamada(resposta.Fases.Single().Etapas.Single().Produtos.Single());
    }

    [Theory(DisplayName = "O resultado de etapa sem fase, ou de fase sem chamadas, é publicado uma vez no processo")]
    [InlineData(null)]
    [InlineData("AVALIACAO")]
    public async Task Consultar_ResultadoDaEtapaForaDeChamadas_PodeSair(string? fase)
    {
        ProdutoDaEtapa resultado = ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
        _consulta.Cronograma(
            [CenarioDosProdutosPrevistos.Fase("AVALIACAO", 1), CenarioDosProdutosPrevistos.Fase(FaseEmChamadas, 2)],
            [CenarioDosProdutosPrevistos.Etapa("Prova objetiva", fase, resultado)]);

        ProdutosPrevistosDoProcessoDto resposta = (await _consulta.Consultar()).Value!;

        resposta.EtapasSemFase.Concat(resposta.Fases.SelectMany(static f => f.Etapas)).Single().Produtos.Single()
            .PodePublicar.Should().BeTrue();
    }

    [Fact(DisplayName = "Na etapa de uma fase em chamadas, o ato que não é resultado sai sozinho: só a fase declara a convocação")]
    public async Task Consultar_AtoDaEtapaQueNaoEResultado_PodeSair()
    {
        ProdutoDaEtapa comunicado = ProdutoDaEtapa.Criar(Materia, null);
        _consulta.Cronograma(
            [CenarioDosProdutosPrevistos.Fase(FaseEmChamadas, 1)],
            [CenarioDosProdutosPrevistos.Etapa("Análise documental", FaseEmChamadas, comunicado)]);

        ProdutosPrevistosDoProcessoDto resposta = (await _consulta.Consultar()).Value!;

        resposta.Fases.Single().Etapas.Single().Produtos.Single().PodePublicar.Should().BeTrue();
    }

    [Theory(DisplayName = "A publicação do resultado sem a chamada é recusada pelo mesmo motivo da consulta")]
    [InlineData(PapelDaPublicacaoPrevista.Preliminar)]
    [InlineData(PapelDaPublicacaoPrevista.Definitivo)]
    public async Task Publicar_ResultadoSemChamada_ERecusado(PapelDaPublicacaoPrevista papel)
    {
        ProdutoDaFase resultado = ProdutoDaFase.Criar(CenarioDaPublicacaoDoProdutoDoEdital.Materia, papel);
        _publicacao.Cronograma(CenarioDaPublicacaoDoProdutoDoEdital.Fase(FaseEmChamadas, 1, resultado));

        await _publicacao.DeveRecusar(_publicacao.Comando(resultado.Id), AtoDoProcessoErrorCodes.ChamadaNaoIndicada);
    }

    [Theory(DisplayName = "Aberto, encerrado ou sem registro, o prazo de recurso não muda a recusa: falta indicar a chamada")]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(null)]
    public async Task Publicar_DefinitivoComPreliminarPublicado_SoPedeAChamada(int? horasAteOFimDoPrazo)
    {
        (AtoDoProcesso preliminar, ProdutoDaFase definitivo) = PreliminarPublicadoComRecurso();
        if (horasAteOFimDoPrazo is { } horas)
        {
            _publicacao.Recursos.ComPrazo(preliminar, CenarioDaPublicacaoDoProdutoDoEdital.Agora.AddHours(horas));
        }

        await _publicacao.DeveRecusar(_publicacao.Comando(definitivo.Id), AtoDoProcessoErrorCodes.ChamadaNaoIndicada);
        ConferirQuePedeAChamada(await _publicacao.Recursos.ItemNaLista(definitivo.Id));
    }

    [Fact(DisplayName = "A falta da chamada sai junto com as recusas do documento e da política de divulgação, nessa ordem")]
    public async Task Publicar_SemChamadaDocumentoNemPolitica_DevolveAsTresRecusas()
    {
        (AtoDoProcesso preliminar, ProdutoDaFase definitivo) = PreliminarPublicadoComRecurso();
        _publicacao.Recursos.ComPrazo(preliminar, CenarioDaPublicacaoDoProdutoDoEdital.Agora.AddHours(1));

        IReadOnlyList<FieldError> recusas = await _publicacao.Recusas(
            _publicacao.Comando(definitivo.Id, politica: false) with { DocumentoPrincipalId = Guid.CreateVersion7() });

        recusas.Select(static r => (r.Field, r.Error.Code)).Should().Equal(
            (null, AtoDoProcessoErrorCodes.ChamadaNaoIndicada),
            ("documentoPrincipalId", AtoDoProcessoErrorCodes.DocumentoNaoEncontrado),
            ("politicaDeDivulgacaoConfirmada", AtoDoProcessoErrorCodes.PoliticaDeDivulgacaoNaoConfirmada));
    }

    [Fact(DisplayName = "Com o preliminar ainda por publicar, a recusa do definitivo é só a falta da chamada")]
    public async Task Publicar_DefinitivoAntesDoPreliminar_SoPedeAChamada()
    {
        (_, ProdutoDaFase definitivo) = _publicacao.ParComRecurso(FimDaCobertura, FaseEmChamadas);

        await _publicacao.DeveRecusar(_publicacao.Comando(definitivo.Id), AtoDoProcessoErrorCodes.ChamadaNaoIndicada);
    }

    [Fact(DisplayName = "A correção de um resultado publicado não pede a chamada: ela já é a do ato corrigido")]
    public async Task Publicar_CorrecaoDoResultado_EAceita()
    {
        ProdutoDaFase resultado = ProdutoDaFase.Criar(CenarioDaPublicacaoDoProdutoDoEdital.Materia, PapelDaPublicacaoPrevista.Preliminar);
        _publicacao.Cronograma(CenarioDaPublicacaoDoProdutoDoEdital.Fase(FaseEmChamadas, 1, resultado));
        AtoDoProcesso publicado = _publicacao.Publicado(CenarioDaPublicacaoDoProdutoDoEdital.Materia, resultado.Id);

        (Result<AtoPublicadoDto> resposta, _) = await _publicacao.Publicar(_publicacao.Comando(resultado.Id, corrige: publicado.Id));

        resposta.IsSuccess.Should().BeTrue(resposta.Error?.Message);
    }

    private (AtoDoProcesso Preliminar, ProdutoDaFase Definitivo) PreliminarPublicadoComRecurso()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = _publicacao.ParComRecurso(FimDaCobertura, FaseEmChamadas);
        return (_publicacao.Publicado(CenarioDaPublicacaoDoProdutoDoEdital.Materia, preliminar.Id), definitivo);
    }

    private static void ConferirQuePedeAChamada(ProdutoPrevistoDto item)
    {
        item.PodePublicar.Should().BeFalse();
        item.Impedimento!.Motivo.Codigo.Should().Be("CHAMADA_NAO_INDICADA");
        item.Impedimento.Mensagem.Should().Be(
            "O resultado de uma fase organizada em chamadas é publicado para cada chamada, e esta publicação não indica a chamada a que ele se refere.");
    }
}
