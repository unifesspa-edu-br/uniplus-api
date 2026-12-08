namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ApoioDaDefinicaoDasRegrasDeDerivacao;

public sealed class VinculosDasDerivacoesRecusadasTests
{
    [Fact]
    public async Task Handle_OperadorInvalidoEValorDesativado_InformaAmbos()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        DadoCandidatoView cor = VocabularioSeed().Single(d => d.Codigo == "COR_RACA") with
        { ValoresDominioDeclarados = [new("PRETA", "Preta", 0, false)] };
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com([.. VocabularioSeed().Where(d => d.Codigo != "COR_RACA"), cor]));
        Result resultado = await HandleAsync(mocks, new(processo.Id, [ConfigDerivado(new RegraDerivacaoInput(0,
            [[Condicao("COR_RACA", "INVALIDO", "PRETA"), Condicao("COR_RACA", "IGUAL", "PRETA")]], "AC"))]));
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].quando[0][0].operador", "CondicaoDnf.OperadorInvalido"),
            ("configuracoes[0]", "VinculoCatalogo.ValorDesativado"));
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
    [Fact]
    public async Task Handle_OrdemInvalidaEDadoDesativadoCitado_InformaAmbos()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        PrepararCatalogo(mocks);
        Result resultado = await HandleAsync(mocks, new(processo.Id, [ConfigDerivado(new RegraDerivacaoInput(-1, [[Condicao("OUTRO", "IGUAL", "A")]], "AC")),
            new("OUTRO", [new(0, null, "A")])]));
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].ordem", "RegraDerivacaoConfigurada.OrdemInvalida"),
            ("configuracoes[0]", "VinculoCatalogo.DadoDesativado"),
            ("configuracoes[1]", "VinculoCatalogo.DadoDesativado"));
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ValorNaDerivacaoRecusadaEDadoEmOutra_OrdenaDadoAntesDoValor()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        PrepararCatalogo(mocks);
        Result resultado = await HandleAsync(mocks, new(processo.Id, [ConfigDerivado(new RegraDerivacaoInput(-1, [[Condicao("COR_RACA", "IGUAL", "PRETA")]], "AC")),
            new("OUTRO", [new(0, null, "A")])]));
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].ordem", "RegraDerivacaoConfigurada.OrdemInvalida"),
            ("configuracoes[1]", "VinculoCatalogo.DadoDesativado"), ("configuracoes[0]", "VinculoCatalogo.ValorDesativado"));
        await mocks.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Resolver_DerivacaoValida_MantemOsVinculosDaConfiguracao()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        ContextoDoCatalogo contexto = ContextoDoCatalogo.De(processo, CatalogoDoConjuntoBasico.Com(VocabularioSeed()));
        ConfiguracaoDerivacaoInput entrada = ConfigDerivado(new RegraDerivacaoInput(0, [[Condicao("COR_RACA", "IGUAL", "PRETA")]], "AC"));
        ResolucaoDaDerivacao resolvida = ResolucaoDasDerivacoes.Resolver(processo, [entrada], contexto).Single();
        resolvida.Configuracao.Should().NotBeNull();
        ConfiguracaoDerivacaoDado configuracao = resolvida.Configuracao!;
        VinculosDeDados anteriores = VinculosDeDados.De([configuracao.CodigoDado],
            configuracao.Regras.SelectMany(r => r.Condicoes).Select(c => (c.Dado, c.Valor)), configuracao.CodigosContribuidos);
        resolvida.Vinculos.Dados.Should().BeEquivalentTo(anteriores.Dados);
        resolvida.Vinculos.Valores.Should().BeEquivalentTo(anteriores.Valores);
    }

    private static void PrepararCatalogo(Mocks mocks)
    {
        DadoCandidatoView cor = VocabularioSeed().Single(d => d.Codigo == "COR_RACA") with
        { ValoresDominioDeclarados = [new("PRETA", "Preta", 0, false)] };
        DadoCandidatoView outro = DadoDerivadoDoCatalogo("OUTRO", "Outro", TipoDoDado.Opcao,
            QuantidadeDeValores.ValorUnico, ["A"], [new("A", "A", 0, true)], FonteValoresDado.Catalogo) with
        { Ativo = false };
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
            [.. VocabularioSeed().Where(d => d.Codigo != "COR_RACA"), cor, outro]));
    }

}
