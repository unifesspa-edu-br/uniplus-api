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

public sealed class DerivacaoInformadaTodasAsRecusasTests
{
    [Fact]
    public async Task Handle_DuasContribuicoesForaDoDominio_InformaCadaCaminho()
    {
        ProcessoSeletivo processo = ProcessoComModalidadeAcEColeta();
        Mocks mocks = NovosMocks(processo, processo.Id);
        PrepararCatalogo(mocks);
        DefinirRegrasDerivacaoCommand command = new(processo.Id,
            [new ConfiguracaoDerivacaoInput("FORMA_CONCLUSAO", [new(0, null, "FORA"), new(1, null, "OUTRO")])]);

        Result resultado = await HandleAsync(mocks, command);

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            ("configuracoes[0].regras[0].contribui", "RegrasDerivacaoDado.ContribuiForaDoDominio"),
            ("configuracoes[0].regras[1].contribui", "RegrasDerivacaoDado.ContribuiForaDoDominio"));
        processo.RegrasDerivacao.Should().BeEmpty();
    }

    private static void PrepararCatalogo(Mocks mocks)
    {
        mocks.DadoCandidatoReader.ListarAsync(Arg.Any<CancellationToken>()).Returns(CatalogoDoConjuntoBasico.Com(
        [
            .. VocabularioSeed(),
            DadoDerivadoDoCatalogo("FORMA_CONCLUSAO", "Forma de conclusão", TipoDoDado.Opcao,
                QuantidadeDeValores.VariosValores, ["EJA"], [new DadoValorDominioViewItem("EJA", "EJA", 0, true)], FonteValoresDado.Catalogo),
        ]));
    }
}
