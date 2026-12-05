namespace Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Services;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;

using static Unifesspa.UniPlus.Configuracao.Application.UnitTests.Commands.CenarioDoHandlerDoModelo;

public sealed class GravacaoDoModeloComModalidadeTests
{
    [Fact]
    public async Task Criar_ItemCitaModalidadeSemRegraPadrao_GravaModelo()
    {
        CenarioDoHandlerDoModelo cenario = new();
        DadoCandidato modalidade = Modalidade();
        Aprovar(modalidade);
        cenario.Dados.ListarTodosAsync(Arg.Any<CancellationToken>()).Returns([cenario.Certificado, modalidade]);
        DadoColetadoInput item = Item("CERTIFICADO", 0);
        item = item with { Regras = item.Regras! with { Exibicao = Quando(ModalidadeDoCandidato.Dado, "AC_PCD") } };

        Result<Guid> resultado = await cenario.CriarAsync(Conteudo(item));

        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(static e => e.Error.Message)));
        await cenario.Repository.Received(1).AdicionarAsync(Arg.Any<ModeloFormulario>(), Arg.Any<CancellationToken>());
    }

    private static DadoCandidato Modalidade() => CriacaoDoDado.Criar(
        new DescritivoDoDado(ModalidadeDoCandidato.Dado, "Modalidade", "Modalidades de concorrência."),
        OrigemDado.Calculado, $"REGRA_DE_CALCULO:{ModalidadeDoCandidato.Dado}",
        new DefinicaoDoDado(TipoDoDado.Opcao, QuantidadeDeValores.VariosValores, FonteValoresDado.Modalidade,
            null, "INSCRICAO", EscopoDado.Candidato, ClassificacaoDeProtecao.Interno, Finalidade, Hipotese), sistema: true).Value!;
}
