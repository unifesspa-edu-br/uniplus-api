namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProdutosPrevistos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CenarioDosProdutosPrevistos;

/// <summary>Verifica os ciclos novos informados pela consulta de produtos previstos.</summary>
public sealed class CicloNovoNaRetificacaoDosProdutosPrevistosTests
{
    private readonly CenarioDosProdutosPrevistos _cenario = new();

    [Theory(DisplayName = "A consulta e a conferência concordam sobre o ciclo do preliminar publicado")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConsultarEConferir_DefinitivoPublicadoOuNao_Concordam(bool publicarDefinitivo)
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);
        _cenario.Publicar(Materia, preliminar.Id);
        CicloNovoNaRetificacaoDto ciclo = (await _cenario.ItemDaFase(preliminar.Id)).CicloNovoNaRetificacao!;
        ciclo.Should().NotBeNull();
        if (publicarDefinitivo)
            _cenario.Publicar(Materia, definitivo.Id);
        CicloNovoNaRetificacaoDto? consultado = (await _cenario.ItemDaFase(preliminar.Id)).CicloNovoNaRetificacao;
        IReadOnlyList<FieldError> recusas = await ConferirAsync(ciclo);
        ConferirConsulta(consultado, ciclo, publicarDefinitivo);
        ConferirRecusa(recusas, publicarDefinitivo);
    }

    private static void ConferirConsulta(CicloNovoNaRetificacaoDto? consultado, CicloNovoNaRetificacaoDto ciclo, bool publicarDefinitivo)
    {
        if (publicarDefinitivo)
            consultado.Should().BeNull();
        else
            consultado.Should().Be(ciclo);
    }

    private async Task<IReadOnlyList<FieldError>> ConferirAsync(CicloNovoNaRetificacaoDto ciclo)
    {
        ConfiguracaoVigente vigente = await _cenario.VigenteAsync();
        ConfiguracaoPublicada configuracao = vigente.Configuracao;
        ServicosDoCongelamentoDeTeste servicos = new ServicosDoCongelamentoDeTeste().ComAtos(_cenario.Atos);
        DadosDaExecucao dados = await servicos.DadosDaExecucao().LerAsync(_cenario.ProcessoId, configuracao, Agora, [], CancellationToken.None);
        CiclosNovosDeclarados declarados = CiclosNovosDoPedido.Ler([new CicloNovoNoPedido(ciclo.FaseChave, ciclo.EtapaChave, ciclo.AtoCodigo, ciclo.Papel)]).Value!;
        return ConferenciaDoCicloNovoDaRetificacao.Conferir(configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas,
            configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas, declarados, dados, new NomesDosTiposDeAto(new Dictionary<string, string>()));
    }

    private static void ConferirRecusa(IReadOnlyList<FieldError> recusas, bool publicado)
    {
        FieldError[] semCicloAberto = [.. recusas.Where(r => r.Error.Code == RetificacaoErrorCodes.CicloNovoDeItemSemPreliminarAberto)];
        if (publicado)
            semCicloAberto.Should().ContainSingle().Which.Field.Should().Be("ciclosNovos[0]");
        else
            semCicloAberto.Should().BeEmpty();
    }

    [Fact(DisplayName = "O preliminar da fase publicado sem confirmação no registro central informa a identificação para novo ciclo")]
    public async Task Consultar_PreliminarDaFasePublicadoSemConfirmacao_DevolveIdentificacao()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);
        _cenario.Publicar(Materia, preliminar.Id);
        (await _cenario.ItemDaFase(preliminar.Id)).CicloNovoNaRetificacao.Should()
            .Be(new CicloNovoNaRetificacaoDto("fase", null, Materia, "PRELIMINAR"));
    }

    [Fact(DisplayName = "O preliminar publicado de uma etapa informa a identificação para novo ciclo")]
    public async Task Consultar_PreliminarDaEtapaPublicado_DevolveIdentificacao()
    {
        ProdutoDaEtapa preliminar = ProdutoDaEtapa.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
        _cenario.Cronograma([Fase("AVALIACAO", 1)], [Etapa("Prova", "AVALIACAO", preliminar)]);
        _cenario.Publicar(Materia, preliminar.Id);
        ProdutosPrevistosDoProcessoDto resposta = (await _cenario.Consultar()).Value!;
        resposta.Fases.Single().Etapas.Single().Produtos.Single().CicloNovoNaRetificacao.Should()
            .Be(new CicloNovoNaRetificacaoDto(null, "etapa", Materia, "PRELIMINAR"));
    }

    [Fact(DisplayName = "Um ciclo declarado e ainda não republicado continua informado para nova retificação")]
    public async Task Projetar_CicloNovoDeclaradoAindaSemRepublicacao_DevolveIdentificacao()
    {
        (ProdutoDaFase preliminar, _) = Par();
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar)]);
        _cenario.Publicar(Materia, preliminar.Id);
        IdentidadeDoItemDoEdital item = _cenario.ItensDoCronograma[preliminar.Id];
        ConfiguracaoVigente vigente = await _cenario.VigenteAsync();
        CiclosDosItensDoEdital ciclos = new(CadeiasDosProdutosPrevistos.De(_cenario.AtosDoProcesso), [new(item, 1)]);
        ProdutoPrevistoDto resultado = ProjecaoDosProdutosPrevistos.Projetar(
            new(CenarioDosProdutosPrevistos.NomeDoProcesso, vigente, ciclos, new HashSet<string>([Materia]), static _ => null!, new RecursosContraOsPreliminares(new Dictionary<Guid, PrazoDeRecurso>(), new HashSet<Guid>(), new Dictionary<Guid, int>(), Agora), new HashSet<Guid>(), static _ => null),
            new(AlcancaOProcessoInteiro: true, [], []))
            .Fases.Single().Produtos.Single();
        resultado.Ciclo.Should().Be(2);
        resultado.CicloNovoNaRetificacao.Should().Be(new CicloNovoNaRetificacaoDto("fase", null, Materia, "PRELIMINAR"));
    }

    [Fact(DisplayName = "O preliminar sem publicação não informa ciclo novo")]
    public async Task Consultar_SemPublicacao_DevolveNulo()
    {
        (ProdutoDaFase preliminar, _) = Par();
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar)]);
        (await _cenario.ItemDaFase(preliminar.Id)).CicloNovoNaRetificacao.Should().BeNull();
    }

    [Fact(DisplayName = "O definitivo publicado encerra o ciclo do preliminar e não informa ciclo novo")]
    public async Task Consultar_DefinitivoPublicado_DevolveNulo()
    {
        (ProdutoDaFase preliminar, ProdutoDaFase definitivo) = Par();
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar, definitivo)]);
        _cenario.Publicar(Materia, preliminar.Id);
        _cenario.Publicar(Materia, definitivo.Id);
        (await _cenario.ItemDaFase(preliminar.Id)).CicloNovoNaRetificacao.Should().BeNull();
        (await _cenario.ItemDaFase(definitivo.Id)).CicloNovoNaRetificacao.Should().BeNull();
    }

    [Fact(DisplayName = "O definitivo de outra fase não fecha o ciclo do preliminar")]
    public async Task Consultar_DefinitivoDeOutraFasePublicado_MantemCicloAberto()
    {
        (ProdutoDaFase preliminar, _) = Par();
        ProdutoDaFase definitivo = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Definitivo);
        _cenario.Cronograma([Fase("INSCRICAO", 1, preliminar), Fase("RESULTADO", 2, definitivo)]);
        _cenario.Publicar(Materia, preliminar.Id);
        _cenario.Publicar(Materia, definitivo.Id);
        (await _cenario.ItemDaFase(preliminar.Id)).CicloNovoNaRetificacao.Should().NotBeNull();
    }

    [Fact(DisplayName = "Um item publicado sem papel não informa ciclo novo")]
    public async Task Consultar_ItemSemPapelPublicado_DevolveNulo()
    {
        ProdutoDaFase item = ProdutoDaFase.Criar(Materia, null);
        _cenario.Cronograma([Fase("INSCRICAO", 1, item)]);
        _cenario.Publicar(Materia, item.Id);
        (await _cenario.ItemDaFase(item.Id)).CicloNovoNaRetificacao.Should().BeNull();
    }
}
