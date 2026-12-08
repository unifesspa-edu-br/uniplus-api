namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDoModeloVinculosDasDerivacoesTests
{
    [Fact]
    public async Task Aplicar_DerivacaoForaDoDominioEValorDesativado_InformaAmbos()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        PredicadoDnf quando = PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar("COR_RACA", Operador.Igual, JsonSerializer.SerializeToElement("AMARELA")).Value!)]).Value!;
        cenario.Dados.ListarRegrasPadraoAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<string, IReadOnlyList<RegraDerivacao>>(StringComparer.Ordinal)
        { ["PERFIL"] = [RegraDerivacao.Criar(quando, "FORA").Value!] });
        DadoColetadoInput item = ItemQueCita(Item("CERTIFICADO", 0), "PERFIL", "ALGUM_DE", new[] { "A" });
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [item]));
        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("modelo", "RegrasDerivacaoDado.ContribuiForaDoDominio"),
            (null, "VinculoCatalogo.ValorDesativado"));
        await cenario.UnitOfWork.DidNotReceive().SalvarAlteracoesAsync(Arg.Any<CancellationToken>());
    }
}
