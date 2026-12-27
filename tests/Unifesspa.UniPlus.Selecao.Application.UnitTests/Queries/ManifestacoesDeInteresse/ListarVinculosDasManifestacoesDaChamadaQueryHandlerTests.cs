namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ManifestacoesDeInteresse;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

using static CenarioDaListaDasManifestacoes;

public sealed class ListarVinculosDasManifestacoesDaChamadaQueryHandlerTests
{
    [Fact]
    public async Task Listar_SemPermissaoDeConsulta_RecusaAntesDeLer()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        (await cenario.ListarVinculosAsync(Pessoa(PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo))).IsFailure.Should().BeTrue();
        cenario.Confirmacoes.ReceivedCalls().Should().BeEmpty();
        cenario.Vinculos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_PaginaVazia_NaoConsultaVinculos()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        (await cenario.ListarVinculosAsync(ComDados())).Value!.Itens.Should().BeEmpty();
        cenario.Fases.ReceivedCalls().Should().BeEmpty();
        cenario.Vinculos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_SemPermissaoDeDados_OmiteVinculoENaoConsulta()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        cenario.Confirmada("000001");
        VinculosDasManifestacoesDaChamada pagina = (await cenario.ListarVinculosAsync(Pessoa(PermissaoSelecao.ManifestacoesDeInteresseConsultar))).Value!;
        using JsonDocument linha = JsonSerializer.SerializeToDocument(pagina.Itens.Single());
        linha.RootElement.EnumerateObject().Select(static campo => campo.Name).Should().Equal("ManifestacaoId");
        cenario.Fases.ReceivedCalls().Should().BeEmpty();
        cenario.Vinculos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_EditalSemDependencia_InformaNaoSeAplica()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        cenario.Confirmada("000001");
        cenario.ComDependenciaDoVinculo(false);
        VinculosDasManifestacoesDaChamada pagina = (await cenario.ListarVinculosAsync(ComDados())).Value!;
        pagina.Itens.Single().VinculoAtivo.Should().Be(Unifesspa.UniPlus.Application.Abstractions.Respostas.CodigoComRotulo<SituacaoDoVinculoAtivo>.De(SituacaoDoVinculoAtivo.NaoSeAplica));
        cenario.Vinculos.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Listar_ComDependencia_RegistraAntesEProjetaPorManifestacao()
    {
        CenarioDaListaDasManifestacoes cenario = new();
        ManifestacaoDeInteresseRecebida primeira = cenario.Confirmada("000001");
        ManifestacaoDeInteresseRecebida segunda = cenario.Confirmada("000002");
        cenario.ComDependenciaDoVinculo(true);
        DecisoesDeAcessoDeTeste pessoa = ComDados();
        cenario.Vinculos.ConsultarAsync(Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(_ => Situacoes(primeira, segunda, pessoa));
        VinculosDasManifestacoesDaChamada pagina = (await cenario.ListarVinculosAsync(pessoa)).Value!;
        pagina.Itens.Select(static item => item.ManifestacaoId).Should().Equal(primeira.Id, segunda.Id);
        pagina.Itens.Select(static item => item.VinculoAtivo).Should().Equal(
            Unifesspa.UniPlus.Application.Abstractions.Respostas.CodigoComRotulo<SituacaoDoVinculoAtivo>.De(SituacaoDoVinculoAtivo.ComVinculo),
            Unifesspa.UniPlus.Application.Abstractions.Respostas.CodigoComRotulo<SituacaoDoVinculoAtivo>.De(SituacaoDoVinculoAtivo.SemVinculo));
    }

    private static Dictionary<Guid, SituacaoDoVinculoAtivo> Situacoes(
        ManifestacaoDeInteresseRecebida primeira, ManifestacaoDeInteresseRecebida segunda, DecisoesDeAcessoDeTeste pessoa)
    {
        pessoa.Verificador.ReceivedCalls().Count(static chamada => chamada.GetMethodInfo().Name == "RegistrarParaCadaAsync").Should().Be(1);
        return new Dictionary<Guid, SituacaoDoVinculoAtivo>
        {
            [primeira.InscricaoId] = SituacaoDoVinculoAtivo.ComVinculo,
            [segunda.InscricaoId] = SituacaoDoVinculoAtivo.SemVinculo,
        };
    }

    private static DecisoesDeAcessoDeTeste ComDados() =>
        Pessoa(PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.DadosPessoaisConsultar);
}
