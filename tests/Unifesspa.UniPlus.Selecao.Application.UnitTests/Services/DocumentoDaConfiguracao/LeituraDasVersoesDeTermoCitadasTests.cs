namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentoDaConfiguracao;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>As versões de termo citadas vão numa só consulta para o documento inteiro; o par que o catálogo não tem fica de fora, sem falha.</summary>
public sealed class LeituraDasVersoesDeTermoCitadasTests
{
    private readonly ITermoConsentimentoReader _termos = Substitute.For<ITermoConsentimentoReader>();

    private static readonly Guid TermoDaConsulta = new("0a1b2c3d-0000-4000-8000-000000000001");
    private static readonly Guid VersaoDaConsulta = new("0a1b2c3d-0000-4000-8000-000000000002");

    private static VersaoTermoConsentimentoView Versao(string codigo, int numero, Guid? termoId = null, Guid? versaoId = null) =>
        new(termoId ?? new("0a1b2c3d-0000-4000-8000-000000000003"), versaoId ?? new("0a1b2c3d-0000-4000-8000-000000000004"), codigo, numero, new ConteudoDaVersaoDoTermo("Consulta de dados", "Autorizo a consulta.", "Lei 12.711/2012", new string('a', 64)));

    [Fact(DisplayName = "Os pares citados vão ao catálogo numa só chamada, e cada versão fica pelo código e pelo número, com o conteúdo que o processo congela")]
    public async Task ParesCitados_VaoNumaSoChamada()
    {
        VersaoTermoConsentimentoView consulta = Versao("CONSULTA_DE_DADOS", 2, TermoDaConsulta, VersaoDaConsulta);
        _termos.ListarVersoesPorCodigoENumeroAsync(default!, default).ReturnsForAnyArgs([consulta, Versao("USO_DE_IMAGEM", 1)]);

        IReadOnlyDictionary<(string Codigo, int Numero), VersaoTermoEscolhida> lidas = await new LeituraDasVersoesDeTermoCitadas(_termos)
            .LerAsync([("CONSULTA_DE_DADOS", 2), ("USO_DE_IMAGEM", 1), ("OUTRO_TERMO", 1)], CancellationToken.None);

        lidas.Keys.Should().BeEquivalentTo([("CONSULTA_DE_DADOS", 2), ("USO_DE_IMAGEM", 1)]);
        lidas[("CONSULTA_DE_DADOS", 2)].Should().Be(new VersaoTermoEscolhida(
            TermoDaConsulta, VersaoDaConsulta, "CONSULTA_DE_DADOS", 2, new ConteudoDaVersaoDoTermo("Consulta de dados", "Autorizo a consulta.", "Lei 12.711/2012", new string('a', 64))));
        (string Codigo, int Numero)[] pedidos = [("CONSULTA_DE_DADOS", 2), ("USO_DE_IMAGEM", 1), ("OUTRO_TERMO", 1)];
        await _termos.Received(1).ListarVersoesPorCodigoENumeroAsync(
            Arg.Is<IReadOnlyCollection<(string Codigo, int Numero)>>(c => c.SequenceEqual(pedidos)), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O par que o catálogo não tem fica de fora, sem exceção")]
    public async Task ParInexistente_FicaDeFora()
    {
        _termos.ListarVersoesPorCodigoENumeroAsync(default!, default).ReturnsForAnyArgs([]);

        IReadOnlyDictionary<(string Codigo, int Numero), VersaoTermoEscolhida> lidas = await new LeituraDasVersoesDeTermoCitadas(_termos)
            .LerAsync([("CONSULTA_DE_DADOS", 9)], CancellationToken.None);

        lidas.Should().BeEmpty();
    }

    [Fact(DisplayName = "O documento sem termo não consulta o catálogo de termos")]
    public async Task SemTermo_NaoConsulta()
    {
        IReadOnlyDictionary<(string Codigo, int Numero), VersaoTermoEscolhida> lidas = await new LeituraDasVersoesDeTermoCitadas(_termos)
            .LerAsync([], CancellationToken.None);

        lidas.Should().BeEmpty();
        await _termos.DidNotReceiveWithAnyArgs().ListarVersoesPorCodigoENumeroAsync(default!, default);
    }
}
