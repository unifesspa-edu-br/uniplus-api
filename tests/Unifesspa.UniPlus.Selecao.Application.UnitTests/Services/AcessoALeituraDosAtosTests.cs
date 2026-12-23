namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CenarioDosProdutosPrevistos;

/// <summary>
/// Que atos cada pessoa lê: quem publica na unidade de uma fase lê os dos itens dela e das etapas dela; o edital, o ato
/// avulso e o que saiu da versão vigente ficam com quem acompanha o processo. A lista e a consulta de um ato decidem igual.
/// </summary>
public sealed class AcessoALeituraDosAtosTests
{
    private static readonly string Acompanhar = PermissaoSelecao.ProcessosAcompanhar.Codigo;

    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly ProdutoDaFase _itemDoCeps = ProdutoDaFase.Criar(Materia, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ProdutoDaFase _itemDaCga = ProdutoDaFase.Criar(OutraMateria, PapelDaPublicacaoPrevista.Preliminar);
    private readonly ProdutoDaEtapa _itemDaEtapaDaCga = ProdutoDaEtapa.Criar(Materia, null);
    private readonly FaseCronograma _doCeps;
    private readonly FaseCronograma _daCga;

    public AcessoALeituraDosAtosTests()
    {
        _doCeps = FaseDaUnidade(UnidadesDeTeste.Ceps, Guid.CreateVersion7(), "INSCRICAO", 1, _itemDoCeps);
        _daCga = FaseDaUnidade(UnidadesDeTeste.Cga, Guid.CreateVersion7(), "HABILITACAO", 2, _itemDaCga);
        _cenario.Cronograma([_doCeps, _daCga], [Etapa("Análise documental", "HABILITACAO", _itemDaEtapaDaCga)]);
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado).QuePublicaNaUnidade(UnidadesDeTeste.Cga.OrigemId);
    }

    [Fact(DisplayName = "A unidade da fase lê o ato do item da fase, o da etapa dela e as correções de cada um")]
    public async Task UnidadeDaFase_LeOsAtosDaFaseEDaEtapa()
    {
        AtoDoProcesso daFase = _cenario.Publicar(OutraMateria, _itemDaCga.Id);
        AtoDoProcesso daEtapa = _cenario.Publicar(Materia, _itemDaEtapaDaCga.Id);

        await ExigirAsync(alcanca: true,
            daFase, daEtapa,
            _cenario.Publicar(OutraMateria, _itemDaCga.Id, corrige: daFase.Id),
            _cenario.Publicar(Materia, _itemDaEtapaDaCga.Id, corrige: daEtapa.Id));
    }

    [Theory(DisplayName = "A unidade da fase lê o ato publicado numa chamada, por uma banca ou consolidado")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnidadeDaFase_LeOAtoComChamadaEBanca(bool porBanca)
    {
        ContextoDaPublicacao contexto = new(Guid.CreateVersion7(), Guid.CreateVersion7(), porBanca ? Guid.CreateVersion7() : null);

        await ExigirAsync(alcanca: true, _cenario.Publicar(OutraMateria, _itemDaCga.Id,
            publicacao: PublicacaoDoItemDoEdital.Original(_cenario.ItensDoCronograma[_itemDaCga.Id], 1, contexto: contexto)));
    }

    [Fact(DisplayName = "A unidade da fase não lê o ato de outra fase, o edital nem o ato avulso com a correção dele")]
    public async Task UnidadeDaFase_NaoLeOsDemais()
    {
        AtoDoProcesso avulso = _cenario.Publicar("AVISO", produtoId: null);

        await ExigirAsync(alcanca: false,
            avulso, _cenario.Publicar("AVISO", produtoId: null, corrige: avulso.Id),
            _cenario.Publicar("EDITAL_ABERTURA", produtoId: null), _cenario.Publicar(Materia, _itemDoCeps.Id));
    }

    [Fact(DisplayName = "O ato da etapa que saiu da versão vigente fica só com quem acompanha o processo")]
    public async Task EtapaRetirada_SoADona()
    {
        AtoDoProcesso daEtapa = _cenario.Publicar(Materia, _itemDaEtapaDaCga.Id);
        _cenario.Cronograma([_doCeps, _daCga], []);

        await ExigirAsync(alcanca: false, daEtapa);

        _cenario.Acesso.QueAcompanhaOProcesso();
        await ExigirAsync(alcanca: true, daEtapa);
    }

    [Fact(DisplayName = "Quando a retificação passa a fase a outra unidade, é a nova que lê os atos já publicados")]
    public async Task UnidadeTrocada_ANovaLeOsAtosJaPublicados()
    {
        AtoDoProcesso doCeps = _cenario.Publicar(Materia, _itemDoCeps.Id);
        AtoDoProcesso daCga = _cenario.Publicar(OutraMateria, _itemDaCga.Id);
        _cenario.Cronograma(
        [
            FaseDaUnidade(UnidadesDeTeste.Cga, _doCeps.TipoFaseOrigemId, "INSCRICAO", 1, _itemDoCeps),
            FaseDaUnidade(UnidadesDeTeste.Ceps, _daCga.TipoFaseOrigemId, "HABILITACAO", 2, _itemDaCga),
        ], []);

        await ExigirAsync(alcanca: true, doCeps);
        await ExigirAsync(alcanca: false, daCga);
    }

    [Fact(DisplayName = "A recusa do ato registra a negativa na unidade dona e na da fase do ato; do ato sem fase e do inexistente, só a da dona")]
    public async Task Recusa_RegistraAsAlternativasDoAto()
    {
        await DoAtoAsync(_cenario.Publicar(Materia, _itemDoCeps.Id));
        _cenario.Acesso.Registrados.Select(static r => (r.Permissao, r.ResourceId)).Should().Equal(
            (Acompanhar, null), (PermissaoSelecao.DocumentosDaFasePublicar.Codigo, _doCeps.Id));

        await DoAtoAsync(_cenario.Publicar("AVISO", produtoId: null));
        await DoAtoAsync(null);
        _cenario.Acesso.Registrados.Skip(2).Should().HaveCount(2).And.OnlyContain(static r => r.Permissao == Acompanhar);
        _cenario.Acesso.Registrados.Should().OnlyContain(static r => !r.Permitido);
    }

    [Fact(DisplayName = "Quem lê o ato não deixa registro de negativa, e o processo inexistente é recusado sem registro")]
    public async Task LeituraPermitidaEProcessoInexistente_SemRegistro()
    {
        AtoDoProcesso ato = _cenario.Publicar(OutraMateria, _itemDaCga.Id);

        (await DoAtoAsync(ato)).IsSuccess.Should().BeTrue();
        Result semProcesso = await _cenario.Acesso.Servico().DoAtoAsync(Guid.CreateVersion7(), ato, CancellationToken.None);

        semProcesso.Error.Should().Be(ErrosDeAtoDoProcesso.NaoEncontrado());
        _cenario.Acesso.Registrados.Should().BeEmpty();
    }

    [Fact(DisplayName = "A falha ao registrar a negativa da leitura do ato segue para quem responde a indisponibilidade")]
    public async Task RegistroIndisponivel_Propaga()
    {
        _cenario.Acesso.Verificador.When(static v => v.RegistrarDesfechoAsync(Arg.Any<IReadOnlyCollection<DecisaoDeAcesso>>(), Arg.Any<IntencaoDoRegistro>(), Arg.Any<CancellationToken>()))
            .Do(static _ => throw new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("registro indisponível")));

        Func<Task> leitura = () => DoAtoAsync(null);

        await leitura.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    private async Task ExigirAsync(bool alcanca, params AtoDoProcesso[] atos)
    {
        AlcanceDasPublicacoes alcance = (await _cenario.Acesso.Servico().DoProcessoAsync(_cenario.ProcessoId, CancellationToken.None)).Value!;
        foreach (AtoDoProcesso ato in atos)
        {
            alcance.AlcancaOAto(ato).Should().Be(alcanca);
            (await DoAtoAsync(ato)).Error.Should().Be(alcanca ? null : ErrosDeAtoDoProcesso.NaoEncontrado());
        }
    }

    private Task<Result> DoAtoAsync(AtoDoProcesso? ato) => _cenario.Acesso.Servico().DoAtoAsync(_cenario.ProcessoId, ato, CancellationToken.None);
}
