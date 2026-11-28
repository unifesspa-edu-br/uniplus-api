namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

/// <summary>
/// O catálogo de dados do candidato é lido uma só vez por documento, quando a coleta ou o desempate citam algum dado; dessa leitura
/// saem o vocabulário do desempate e a cópia de cada dado que a coleta cita. O dado que o catálogo não tem fica de fora, sem falha.
/// </summary>
public sealed class LeituraDosDadosDoCandidatoCitadosTests
{
    private static readonly CodigosCitadosPorCadastro SemCodigos = new([], null, [], [], [], null, [], []);
    private static readonly (string Codigo, string Versao) CondicaoSobreDado = (RegraDeDesempate.CondicaoSobreDado.Codigo(), "v1");

    private readonly IFatoCandidatoReader _catalogo = Substitute.For<IFatoCandidatoReader>();

    private LeituraDosDadosDoCandidatoCitados Leitura() => new(_catalogo);

    private static FatoCandidatoView Dado(string codigo) => CenarioDosCriteriosDeDesempate.FatosDoCatalogo()[0] with { Codigo = codigo };

    private void CatalogoTem(params string[] codigos) =>
        _catalogo.ListarAsync(Arg.Any<CancellationToken>()).Returns([.. codigos.Select(Dado)]);

    [Fact(DisplayName = "A coleta e o desempate que citam dado leem o catálogo uma só vez")]
    public async Task ColetaEDesempateJuntos_LeemOCatalogoUmaVez()
    {
        CatalogoTem("RENDA_FAMILIAR");

        DadosDoCandidatoLidos lidos = await Leitura().LerAsync(
            SemCodigos with { Regras = [CondicaoSobreDado], DadosDoCandidato = ["RENDA_FAMILIAR"] }, CancellationToken.None);

        await _catalogo.Received(1).ListarAsync(Arg.Any<CancellationToken>());
        lidos.DadosDoDesempate.Keys.Should().Equal("RENDA_FAMILIAR");
        lidos.DadosDaColeta.Keys.Should().Equal("RENDA_FAMILIAR");
    }

    [Fact(DisplayName = "O vocabulário do desempate é o mesmo de antes: o do catálogo inteiro, com os descritores dos dados que o desempate admite")]
    public async Task VocabularioDoDesempate_ECatalogoInteiro()
    {
        CatalogoTem("RENDA_FAMILIAR", "COR_RACA");

        DadosDoCandidatoLidos lidos = await Leitura().LerAsync(
            SemCodigos with { Regras = [CondicaoSobreDado], DadosDoCandidato = ["COR_RACA"] }, CancellationToken.None);

        lidos.DadosDoDesempate.Keys.Should().BeEquivalentTo("RENDA_FAMILIAR", "COR_RACA");
        lidos.DadosDaColeta.Keys.Should().Equal("COR_RACA");
    }

    [Fact(DisplayName = "Só a coleta cita dado: o catálogo é lido, e o vocabulário do desempate fica vazio")]
    public async Task SoColeta_NaoTrazVocabularioDoDesempate()
    {
        CatalogoTem("RENDA_FAMILIAR");

        DadosDoCandidatoLidos lidos = await Leitura().LerAsync(SemCodigos with { DadosDoCandidato = ["RENDA_FAMILIAR"] }, CancellationToken.None);

        await _catalogo.Received(1).ListarAsync(Arg.Any<CancellationToken>());
        lidos.DadosDoDesempate.Should().BeEmpty();
    }

    [Fact(DisplayName = "Só o desempate cita dado: o catálogo é lido, e nenhum dado da coleta é devolvido")]
    public async Task SoDesempate_NaoTrazDadoDaColeta()
    {
        CatalogoTem("RENDA_FAMILIAR");

        DadosDoCandidatoLidos lidos = await Leitura().LerAsync(SemCodigos with { Regras = [CondicaoSobreDado] }, CancellationToken.None);

        await _catalogo.Received(1).ListarAsync(Arg.Any<CancellationToken>());
        lidos.DadosDoDesempate.Keys.Should().Equal("RENDA_FAMILIAR");
        lidos.DadosDaColeta.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem dado citado pela coleta nem desempate por condição, o catálogo não é consultado")]
    public async Task SemCitacao_NaoConsultaOCatalogo()
    {
        DadosDoCandidatoLidos lidos = await Leitura().LerAsync(
            SemCodigos with { Regras = [(RegraDeDesempate.MaiorIdade.Codigo(), "v1")] }, CancellationToken.None);

        await _catalogo.DidNotReceiveWithAnyArgs().ListarAsync(default);
        lidos.DadosDoDesempate.Should().BeEmpty();
        lidos.DadosDaColeta.Should().BeEmpty();
    }

    [Fact(DisplayName = "O dado que o catálogo não tem fica de fora, sem falha, e o que ele tem traz o fato e a cópia do catálogo")]
    public async Task DadoInexistente_FicaDeFora()
    {
        CatalogoTem("RENDA_FAMILIAR");

        DadosDoCandidatoLidos lidos = await Leitura().LerAsync(
            SemCodigos with { DadosDoCandidato = ["RENDA_FAMILIAR", "DADO_QUE_NAO_EXISTE"] }, CancellationToken.None);

        lidos.DadosDaColeta.Keys.Should().Equal("RENDA_FAMILIAR");
        lidos.DadosDaColeta["RENDA_FAMILIAR"].Fato.Codigo.Should().Be("RENDA_FAMILIAR");
        lidos.DadosDaColeta["RENDA_FAMILIAR"].Fato.Dominio.Should().Be(TipoDoDado.SimOuNao);
        lidos.DadosDaColeta["RENDA_FAMILIAR"].Copia.ClassificacaoProtecao.Should().Be("PESSOAL");
        lidos.DadosDaColeta["RENDA_FAMILIAR"].Copia.Descricao.Should().Be("Descrição do fato.");
    }
}
