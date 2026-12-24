namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;
using NSubstitute.Extensions;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Errors;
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
/// Quem consulta a classificação na unidade da fase entra na lista dos itens previstos, e só nela: os atos, as publicações de um
/// item e a publicação continuam recusados. O acesso dela a dado pessoal é registrado quando é essa permissão que dá a entrada.
/// </summary>
public sealed class AcessoAosItensDaClassificacaoTests
{
    private static readonly Guid Ceps = UnidadesDeTeste.Ceps.OrigemId;
    private static readonly Guid Cga = UnidadesDeTeste.Cga.OrigemId;
    private static readonly string Acompanhar = PermissaoSelecao.ProcessosAcompanhar.Codigo;
    private static readonly string Publicar = PermissaoSelecao.DocumentosDaFasePublicar.Codigo;
    private static readonly string Consultar = PermissaoSelecao.ClassificacaoConsultar.Codigo;

    private readonly CenarioDosProdutosPrevistos _cenario = new();
    private readonly ProdutoDaFase _itemDaCga = ProdutoDaFase.Criar(OutraMateria, PapelDaPublicacaoPrevista.Preliminar);
    private readonly FaseCronograma _doCeps;
    private readonly FaseCronograma _daCga;

    public AcessoAosItensDaClassificacaoTests()
    {
        _doCeps = FaseDaUnidade(UnidadesDeTeste.Ceps, Guid.CreateVersion7(), "INSCRICAO", 1, ProdutoDaFase.Criar(Materia, null));
        _daCga = FaseDaUnidade(UnidadesDeTeste.Cga, Guid.CreateVersion7(), "RESULTADO", 2, _itemDaCga);
        _cenario.Cronograma([_doCeps, _daCga, FaseDaUnidade(null, Guid.CreateVersion7(), "MATRICULA", 3)], []);
        _cenario.Acesso.QueAcompanhaOProcesso(ResultadoDoAcesso.Negado);
    }

    [Fact(DisplayName = "Quem só consulta a classificação na unidade da fase alcança nela os itens que a decidem, e não a fase inteira nem a publicação")]
    public async Task SoClassificacao_AlcancaOsItensQueADecidem()
    {
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Cga);

        AlcanceDasPublicacoes alcance = (await DosItensAsync()).Value!;

        alcance.FasesEmQueConsultaAClassificacao.Select(static f => f.Id).Should().Equal(_daCga.Id);
        alcance.VeOItemPrevisto(_daCga.Id, decideClassificacao: true).Should().BeTrue();
        alcance.VeOItemPrevisto(_daCga.Id, decideClassificacao: false).Should().BeFalse();
        alcance.VeOItemPrevisto(_doCeps.Id, decideClassificacao: true).Should().BeFalse();
        alcance.AlcancaAFase(_daCga.Id).Should().BeFalse();
        alcance.PodePublicarNaFase(_daCga.Id).Should().BeFalse();
    }

    [Theory(DisplayName = "Quem acompanha o processo ou publica na fase alcança qualquer item dela, decida ou não a classificação")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AcompanhaOuPublica_AlcancaQualquerItemDaFase(bool acompanha)
    {
        _ = acompanha ? _cenario.Acesso.QueAcompanhaOProcesso() : _cenario.Acesso.QuePublicaNaUnidade(Cga);

        AlcanceDasPublicacoes alcance = (await DosItensAsync()).Value!;

        new[] { true, false }.Should().OnlyContain(decide => alcance.VeOItemPrevisto(_daCga.Id, decide));
        alcance.VeOItemPrevisto(_doCeps.Id, decideClassificacao: true).Should().Be(acompanha);
    }

    [Fact(DisplayName = "A entrada pela classificação deixa um só registro, o do acesso permitido na fase")]
    public async Task SoClassificacao_UmRegistro()
    {
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Ceps).QueConsultaAClassificacaoNaUnidade(Cga);

        await DosItensAsync();

        _cenario.Acesso.Registrados.Select(static r => (r.Permissao, r.ResourceId, r.Permitido)).Should().Equal((Consultar, _doCeps.Id, true));
        await _cenario.Acesso.Verificador.ReceivedWithAnyArgs(1).RegistrarDesfechoAsync(default!, default, default);
    }

    [Theory(DisplayName = "Quem também acompanha o processo ou publica em alguma fase não deixa registro de acesso")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TambemAcompanhaOuPublica_SemRegistro(bool acompanha)
    {
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Ceps);
        _ = acompanha ? _cenario.Acesso.QueAcompanhaOProcesso() : _cenario.Acesso.QuePublicaNaUnidade(Cga);

        (await DosItensAsync()).IsSuccess.Should().BeTrue();

        _cenario.Acesso.Registrados.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com a permissão só em outra unidade, a recusa é a do processo inexistente, e cada negativa é registrada na ordem avaliada")]
    public async Task OutraUnidade_RecusaDoInexistente()
    {
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Guid.CreateVersion7()).QueConsultaAClassificacaoNaUnidade(_cenario.Acesso.UnidadeDona);

        Result<AlcanceDasPublicacoes> recusa = await DosItensAsync();
        Result<AlcanceDasPublicacoes> inexistente = await _cenario.Acesso.Servico().DosItensPrevistosAsync(Guid.CreateVersion7(), CancellationToken.None);

        recusa.Error.Should().Be(AcessoAoProcesso.NaoEncontrado()).And.Be(inexistente.Error);
        _cenario.Acesso.Registrados.Select(static r => (r.Permissao, r.ResourceId, r.Permitido)).Should().Equal(
            (Acompanhar, null, false), (Publicar, _doCeps.Id, false), (Publicar, _daCga.Id, false),
            (Consultar, _doCeps.Id, false), (Consultar, _daCga.Id, false));
    }

    [Fact(DisplayName = "Quem consulta a classificação e está inscrito no processo é impedido, com a tentativa registrada")]
    public async Task Inscrita_Impedida()
    {
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Cga, ResultadoDoAcesso.Impedido);

        (await DosItensAsync()).Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso);

        _cenario.Acesso.Registrados.Should().Contain(static r => r.Permissao == Consultar && r.Resultado == ResultadoDoAcesso.Impedido);
    }

    [Fact(DisplayName = "O aceite pendente do termo de confidencialidade mantém a recusa própria dele")]
    public async Task AceitePendente_RecusaPropria()
    {
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Cga, ResultadoDoAcesso.AceiteDoTermoDeConfidencialidadePendente);

        (await DosItensAsync()).Error.Should().Be(ErrosDoAcesso.AceiteDoTermoDeConfidencialidadePendente);
    }

    [Fact(DisplayName = "Mesmo com o acesso permitido, a falha ao registrá-lo segue para quem responde a indisponibilidade")]
    public async Task RegistroIndisponivel_Propaga()
    {
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Cga);
        _cenario.Acesso.Verificador.Configure().RegistrarDesfechoAsync(default!, default, default)
            .ReturnsForAnyArgs(_ => Task.FromException(new RegistroDeAcessoNaoGravadoException(new InvalidOperationException("registro indisponível"))));

        Func<Task> leitura = DosItensAsync;

        await leitura.Should().ThrowAsync<RegistroDeAcessoNaoGravadoException>();
    }

    [Fact(DisplayName = "Consultar a classificação não abre a lista de atos, o ato, as publicações do item nem a publicação dele")]
    public async Task OutrasLeituras_ContinuamRecusadas()
    {
        _cenario.Acesso.QueConsultaAClassificacaoNaUnidade(Cga);
        AtoDoProcesso ato = _cenario.Publicar(OutraMateria, _itemDaCga.Id);
        AcessoALeituraDasPublicacoes leitura = _cenario.Acesso.Servico();
        AcessoAPublicacaoDaFase publicacao = new(_cenario.Acesso.Verificador, _cenario.Acesso.Fases);

        (await leitura.DoProcessoAsync(_cenario.ProcessoId, CancellationToken.None)).Error.Should().Be(AcessoAoProcesso.NaoEncontrado());
        (await leitura.DoAtoAsync(_cenario.ProcessoId, ato, CancellationToken.None)).Error.Should().Be(ErrosDeAtoDoProcesso.NaoEncontrado());
        (await leitura.DoItemDoEditalAsync(_cenario.ProcessoId, IdentidadeDoItemDoEdital.DaFase(_daCga, _itemDaCga).Chave, CancellationToken.None)).Error.Should().Be(ErrosDeAtoDoProcesso.NaoEncontrado());
        (await publicacao.ExigirAsync(_cenario.ProcessoId, _itemDaCga.Id, CancellationToken.None))
            .Error.Should().Be(AcessoAPublicacaoDaFase.PublicacaoPrevistaNaoEncontrada);
        _cenario.Acesso.Registrados.Should().NotContain(static r => r.Permissao == Consultar);
    }

    private Task<Result<AlcanceDasPublicacoes>> DosItensAsync() =>
        _cenario.Acesso.Servico().DosItensPrevistosAsync(_cenario.ProcessoId, CancellationToken.None);
}
