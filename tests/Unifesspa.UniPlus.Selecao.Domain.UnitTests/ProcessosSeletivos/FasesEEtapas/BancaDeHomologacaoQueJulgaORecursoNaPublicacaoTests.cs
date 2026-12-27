namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

/// <summary>
/// A banca de homologação das inscrições é a que julga o recurso da homologação, quando não há banca dedicada no lugar. Ela pode
/// decidir por ato individual, sem declarar a votação do recurso, e o processo publica.
/// </summary>
public sealed class BancaDeHomologacaoQueJulgaORecursoNaPublicacaoTests
{
    private static RegraDeDeliberacao AtoIndividualSemVotacao() =>
        RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(ModoDeDeliberacao.AtoIndividual.Codigo(), 1, 0, new(null, null, null, null, null))).Value!;

    private static ProcessoSeletivo ProcessoComABancaDeHomologacao(RegraDeDeliberacao regra, bool informaForma = true)
    {
        BancaRequerida deHomologacao = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.HomologacaoDasInscricoes), [], regra);
        if (informaForma)
            deHomologacao.DeclararDistribuicaoDosCadastros(null, "MANUAL", "banca");
        ProcessoSeletivo processo = ApoioConformidadePublicabilidadeEstrutural.ProcessoConforme();

        FaseCronograma fase = ApoioConformidadePublicabilidadeEstrutural.FaseBaseDaImportacao(bancas: [deHomologacao, BancasDeTeste.DaFase(TipoDeBanca.ImportacaoDeCandidatos)]);
        ApoioConformidadePublicabilidadeEstrutural.TrocarCronogramaComFormularioDoRecurso(processo, [fase], fase);

        return processo;
    }

    private static FieldError[] Causas(ProcessoSeletivo processo) =>
        [.. ConfiguracaoAptaACongelar.Conferir(processo.Id, processo.Declaracao(), CadastrosDeTeste.Para(processo)).Errors];

    [Fact]
    public void BancaDeHomologacao_SemFormaDeAtribuicao_Recusa()
    {
        ProcessoSeletivo processo = ProcessoComABancaDeHomologacao(AtoIndividualSemVotacao(), false);
        Causas(processo).Should().Contain(causa => causa.Error.Code == "Banca.FormaDeAtribuicaoObrigatoria" &&
            causa.Field == "fases[0].bancasRequeridas[0].formaDeAtribuicaoAosAvaliadores");
    }

    [Fact(DisplayName = "A banca de homologação das inscrições que decide por ato individual sem votação do recurso publica")]
    public void BancaDeHomologacao_AtoIndividualSemVotacao_Publica()
    {
        ProcessoSeletivo processo = ProcessoComABancaDeHomologacao(AtoIndividualSemVotacao());

        Causas(processo).Should().BeEmpty();
        ApoioConformidadePublicabilidadeEstrutural.Publicar(processo).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void BancaDeHomologacao_QuemAvaliouComFaixaDeIntegrantes_Publica()
    {
        RegraDeDeliberacao regra = RegraDeDeliberacao.Criar(new DeclaracaoDaDeliberacao(
            ModoDeDeliberacao.AtoIndividual.Codigo(), null, 0, new(null, null, null, null, null), new(1, 100))).Value!;
        ProcessoSeletivo processo = ProcessoComABancaDeHomologacao(regra);
        BancaRequerida banca = processo.CronogramaFases.Single().BancasRequeridas.First();
        banca.DeclararDistribuicaoDosCadastros(null, "MANUAL", "banca", "QUEM_AVALIOU").IsSuccess.Should().BeTrue();
        banca.DeclararImpedimentoDeQuemAvaliou(false);
        Causas(processo).Should().BeEmpty();
        ApoioConformidadePublicabilidadeEstrutural.Publicar(processo).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O painel não deixa item algum vermelho com a banca de homologação em ato individual sem votação")]
    public void BancaDeHomologacao_AtoIndividualSemVotacao_NenhumItemVermelho()
    {
        ProcessoSeletivo processo = ProcessoComABancaDeHomologacao(AtoIndividualSemVotacao());

        ApoioConformidadePublicabilidadeEstrutural.SoEstesItensVermelhos(processo);
    }

    [Fact(DisplayName = "A mesma banca de homologação, com a regra de votação, publica sem recusa de deliberação")]
    public void BancaDeHomologacao_ComVotacao_NaoERecusada()
    {
        ProcessoSeletivo processo = ProcessoComABancaDeHomologacao(BancasDeTeste.Regra());

        Causas(processo).Should().BeEmpty();
        ApoioConformidadePublicabilidadeEstrutural.Publicar(processo).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A banca de homologação em ato individual sem votação não é recusada quando há banca dedicada a julgar o recurso no lugar")]
    public void BancaDeHomologacao_ComBancaDedicadaNoLugar_NaoERecusada()
    {
        BancaRequerida deHomologacao = BancaRequerida.Criar(ChaveLocal.Criar("banca").Value, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.HomologacaoDasInscricoes), [], AtoIndividualSemVotacao());
        ProcessoSeletivo processo = ApoioConformidadePublicabilidadeEstrutural.ProcessoConforme();

        FaseCronograma fase = ApoioConformidadePublicabilidadeEstrutural.FaseBaseDaImportacao(bancas: [deHomologacao, BancasDeTeste.DaFase(TipoDeBanca.ImportacaoDeCandidatos), BancasDeTeste.DeRecursosDaFase()]);
        ApoioConformidadePublicabilidadeEstrutural.TrocarCronogramaComFormularioDoRecurso(processo, [fase], fase);

        Causas(processo).Should().BeEmpty();
    }
}
