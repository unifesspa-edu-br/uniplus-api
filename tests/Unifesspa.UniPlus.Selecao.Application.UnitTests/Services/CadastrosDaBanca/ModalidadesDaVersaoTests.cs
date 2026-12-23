namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.CadastrosDaBanca;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ModalidadesDaVersaoTests
{
    [Theory]
    [InlineData("AC", true)]
    [InlineData("LB_Q", false)]
    public void Projetar_Modalidade_UsaONomeDaVersaoOuOCodigoQuandoElaNaoAOferece(string codigo, bool oferecida)
    {
        ConfiguracaoDistribuicaoVagas oferta = ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia();

        ModalidadesDaVersao.Projetar(Versao(oferta), codigo)
            .Should().Be(new ModalidadeDoCadastroDto(codigo, oferecida ? oferta.Modalidades.Single().Nome : codigo));
    }

    private static ConfiguracaoVigente Versao(ConfiguracaoDistribuicaoVagas oferta)
    {
        ConfiguracaoPublicada semVagas = VersoesPublicadasDeTeste.Versao([], []);
        ConfiguracaoPublicada comVagas = new(semVagas.Cronograma, semVagas.Avaliacao, new VagasDeclaradas([oferta], new(null, false), false, null, null,
            AtendimentoEspecializado.Criar([], [], []).Value!, null),
            semVagas.Exigencias, semVagas.Coleta, semVagas.DivulgacaoETaxa, null);
        return new(Guid.CreateVersion7(), 1, comVagas, null!, new Dictionary<string, TipoDeAtoCongelado>(), new Dictionary<string, DadoDerivadoCongelado>(), null!);
    }
}
