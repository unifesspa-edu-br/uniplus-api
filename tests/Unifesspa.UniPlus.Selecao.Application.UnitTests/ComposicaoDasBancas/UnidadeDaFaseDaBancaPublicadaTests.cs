namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.ComposicaoDasBancas;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Application.Queries.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A banca e a unidade que conduz a fase dela saem de uma só leitura da versão publicada vigente: a versão que troca a
/// unidade entre duas leituras nunca mistura a banca de uma com a unidade da outra.
/// </summary>
public sealed class UnidadeDaFaseDaBancaPublicadaTests
{
    [Fact]
    public async Task BancasPublicadas_BancaDaVersao_TrazAUnidadeDaFaseDessaMesmaVersao()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        BancasPublicadas publicadas = (await Ler(c)).Value!;

        publicadas.DaBanca(publicadas.Bancas.Buscar(c.Primeira.Banca)!).Should().Be(new UnidadeDaFase(c.Primeira.Fase, UnidadesDeTeste.Ceps.OrigemId));
        publicadas.DaBanca(publicadas.Bancas.Buscar(c.Segunda.Banca)!).Should().Be(new UnidadeDaFase(c.Segunda.Fase, UnidadesDeTeste.Ceps.OrigemId));
    }

    [Fact]
    public async Task BancasPublicadas_VersaoQueTrocaAUnidade_CadaLeituraTrazASuaUnidadeSemMisturar()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        EnvelopeReidratado primeiraVersao = c.DocumentoPublicado;
        EnvelopeReidratado segundaVersao = CenarioDaConsultaDeConta.DocumentoPublicadoNaUnidade(UnidadesDeTeste.Cga);
        c.Codecs.Reidratar(default!).ReturnsForAnyArgs(Result<EnvelopeReidratado>.Success(primeiraVersao), Result<EnvelopeReidratado>.Success(segundaVersao));

        BancasPublicadas daPrimeira = (await Ler(c)).Value!;
        BancasPublicadas daSegunda = (await Ler(c)).Value!;

        daPrimeira.UnidadesDasFases.Values.Should().OnlyContain(unidade => unidade.UnidadeId == UnidadesDeTeste.Ceps.OrigemId);
        daSegunda.UnidadesDasFases.Values.Should().OnlyContain(unidade => unidade.UnidadeId == UnidadesDeTeste.Cga.OrigemId);
        daPrimeira.Bancas.Buscar(c.Primeira.Banca).Should().NotBeNull();
        daPrimeira.Bancas.Buscar(c.Segunda.Banca).Should().NotBeNull();
        daSegunda.Bancas.Buscar(c.Primeira.Banca).Should().BeNull();
        daSegunda.Bancas.Buscar(c.Segunda.Banca).Should().BeNull();
    }

    [Fact]
    public async Task Consultar_VersaoQueTrocaAUnidadeEntreDuasLeituras_LeUmaSoVezEAvaliaNaUnidadeDaVersaoDaBanca()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();
        EnvelopeReidratado outraVersao = CenarioDaConsultaDeConta.DocumentoPublicadoNaUnidade(UnidadesDeTeste.Cga);
        c.Codecs.Reidratar(default!).ReturnsForAnyArgs(Result<EnvelopeReidratado>.Success(c.DocumentoPublicado), Result<EnvelopeReidratado>.Success(outraVersao));

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta());

        resultado.IsSuccess.Should().BeTrue();
        await c.Processos.Received(1).ObterVersaoAtualAsync(c.Processo, Arg.Any<CancellationToken>());
        c.Codecs.Received(1).Reidratar(Arg.Any<VersaoConfiguracao>());
        ResourceContext recurso = c.RecursosAvaliados.Should().ContainSingle().Subject!;
        recurso.UnidadeProprietariaId.Should().Be(UnidadesDeTeste.Ceps.OrigemId);
        recurso.ResourceId.Should().Be(c.Primeira.Banca);
    }

    [Fact]
    public async Task Consultar_BancaDeOutraFaseDaVersao_RecusaSemUsarAUnidadeDaFaseDoEndereco()
    {
        CenarioDaConsultaDeConta c = await CenarioDaConsultaDeConta.CriarAsync();

        Result<ContaParaDesignacaoDto> resultado = await c.Consultar(c.Consulta(banca: (Guid.NewGuid(), c.Primeira.Banca)));

        resultado.IsFailure.Should().BeTrue();
        c.RecursosAvaliados.Should().ContainSingle().Which!.UnidadeProprietariaId.Should().BeNull();
    }

    private static Task<Result<BancasPublicadas?>> Ler(CenarioDaConsultaDeConta c) =>
        BancasPublicadasDoProcesso.LerAsync(c.Processos, c.Codecs, c.Processo, CancellationToken.None);
}
