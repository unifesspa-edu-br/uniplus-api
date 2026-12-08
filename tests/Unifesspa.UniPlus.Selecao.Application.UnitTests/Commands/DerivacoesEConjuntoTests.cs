namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ApoioDaDefinicaoDasRegrasDeDerivacao;

public sealed class DerivacoesEConjuntoTests
{
    [Fact]
    public async Task Handle_AlvoNaoDerivavelColideComColeta_RecusaSomenteOAlvo()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new(processo.Id, [new("COR_RACA", [new(0, null, "PRETA")])]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].codigoDado", "ConfiguracaoDerivacaoDado.DadoNaoDerivavel"));
    }

    [Fact]
    public async Task Handle_RecusaNaRegraEColisao_RetornaAmbas()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        PrepararDadoColetadoDerivavel(mocks);
        Result resultado = await HandleAsync(mocks, new(processo.Id, [new("COR_RACA", [new(-1, null, "PRETA")])]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].ordem", "RegraDerivacaoConfigurada.OrdemInvalida"),
            ("[0].codigoDado", "ConfiguracaoDerivacaoDado.CodigoDadoDuplicado"));
    }

    [Fact]
    public async Task Handle_DuplicadaAntesDaColisao_ColisaoSaiPrimeiro()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        PrepararDadoColetadoDerivavel(mocks);
        Result resultado = await HandleAsync(mocks, new(processo.Id, [ConfigDerivado(new RegraDerivacaoInput(0, null, "AC")),
            ConfigDerivado(new RegraDerivacaoInput(0, null, "AC")), new("COR_RACA", [new(0, null, "PRETA")])]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("[2].codigoDado", "ConfiguracaoDerivacaoDado.CodigoDadoDuplicado"),
            ("[1].codigoDado", "ConfiguracaoDerivacaoDado.CodigoDadoDuplicado"));
    }

    [Fact]
    public async Task Handle_DominioNaoEnumeradoEOrdemInvalida_RecusaSomenteAOrdem()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        DadoCandidatoView dado = DadoDerivadoDoCatalogo("LIVRE", "Livre", TipoDoDado.Opcao,
            QuantidadeDeValores.ValorUnico, null, [], null);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com([.. VocabularioSeed(), dado]));
        Result resultado = await HandleAsync(mocks, new(processo.Id, [new("LIVRE", [new(-1, null, "QUALQUER")])]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].ordem", "RegraDerivacaoConfigurada.OrdemInvalida"));
    }

    [Fact]
    public async Task Handle_CategoricoSemCodigoEAutorreferente_RetornaAmbas()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        Result resultado = await HandleAsync(mocks, new(processo.Id,
            [ConfigDerivado(new RegraDerivacaoInput(0, [[Condicao(Derivado, "IGUAL", "AC")]], null))]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras", "ConfiguracaoDerivacaoDado.ContribuicaoIncoerenteComODominio"),
            ("configuracoes[0].regras", "RegrasDerivacaoDado.DerivacaoAutorreferente"));
    }

    [Fact]
    public async Task Handle_ValorEDadoDesativados_RecusaPrimeiroODado()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        PrepararDesativados(mocks);
        Result resultado = await HandleAsync(mocks, new(processo.Id,
            [ConfigDerivado(new RegraDerivacaoInput(0, null, "AC")), new("OUTRO", [new(0, null, "A")])]));

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[1]", "VinculoCatalogo.DadoDesativado"),
            ("configuracoes[0]", "VinculoCatalogo.ValorDesativado"));
    }

    private static void PrepararDesativados(Mocks mocks)
    {
        DadoCandidatoView primeiro = VocabularioSeed().Single(static d => d.Codigo == Derivado) with
        { ValoresDominioDeclarados = [new DadoValorDominioViewItem("AC", "Ampla", 0, false)] };
        DadoCandidatoView segundo = DadoDerivadoDoCatalogo("OUTRO", "Outro", TipoDoDado.Opcao,
            QuantidadeDeValores.ValorUnico, ["A"], [new DadoValorDominioViewItem("A", "A", 0, true)], FonteValoresDado.Catalogo) with
        { Ativo = false };
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(
            CatalogoDoConjuntoBasico.Com([.. VocabularioSeed().Where(static d => d.Codigo != Derivado), primeiro, segundo]));
    }

    private static void PrepararDadoColetadoDerivavel(Mocks mocks)
    {
        DadoCandidatoView dado = DadoDerivadoDoCatalogo("COR_RACA", "Cor", TipoDoDado.Opcao,
            QuantidadeDeValores.ValorUnico, ["PRETA"], [new DadoValorDominioViewItem("PRETA", "Preta", 0, true)], FonteValoresDado.Catalogo);
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(
            CatalogoDoConjuntoBasico.Com([.. VocabularioSeed().Where(static d => d.Codigo != "COR_RACA"), dado]));
    }
}
