namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class NascimentoNaPrimeiraPublicacaoTests
{
    [Fact(DisplayName = "O processo nasce em memória com o id do rascunho, a unidade dona e a situação de rascunho")]
    public void Nascer_TrazOIdOUnidadeEASituacao()
    {
        Guid id = Guid.CreateVersion7();
        Guid unidade = Guid.CreateVersion7();
        ConfiguracaoDeclarada declarada = ProcessoConformeFactory.Criar().Declaracao();

        ProcessoSeletivo nascido = ProcessoSeletivo.NascerDoDocumentoDoRascunho(id, unidade, declarada);

        nascido.Id.Should().Be(id);
        nascido.UnidadeAdministradoraOrigemId.Should().Be(unidade);
        nascido.Situacao.Should().Be(SituacaoDoProcessoSeletivo.Rascunho);
        nascido.Identidade.Should().BeSameAs(declarada.Identidade);
    }

    [Fact(DisplayName = "A declaração do processo nascido tem as mesmas partes da configuração recebida, na mesma ordem")]
    public void Nascer_DeclaraAMesmaConfiguracao()
    {
        ConfiguracaoDeclarada declarada = ProcessoConformeFactory.Criar().Declaracao();

        ConfiguracaoDeclarada doNascido = ProcessoSeletivo.NascerDoDocumentoDoRascunho(Guid.CreateVersion7(), Guid.CreateVersion7(), declarada).Declaracao();

        ConferirCronogramaAvaliacaoEVagas(declarada, doNascido);
        ConferirExigenciasColetaEDivulgacao(declarada, doNascido);
    }

    private static void ConferirCronogramaAvaliacaoEVagas(ConfiguracaoDeclarada declarada, ConfiguracaoDeclarada doNascido)
    {
        doNascido.Cronograma.CronogramaFases.Should().Equal(declarada.Cronograma.CronogramaFases);
        doNascido.Cronograma.Localidade.Should().Be(declarada.Cronograma.Localidade);
        doNascido.Avaliacao.Etapas.Should().Equal(declarada.Avaliacao.Etapas);
        doNascido.Avaliacao.CriteriosDesempate.Should().Equal(declarada.Avaliacao.CriteriosDesempate);
        doNascido.Avaliacao.Classificacao.Should().BeSameAs(declarada.Avaliacao.Classificacao);
        doNascido.Vagas.DistribuicaoVagas.Should().Equal(declarada.Vagas.DistribuicaoVagas);
        doNascido.Vagas.AplicaFada.Should().Be(declarada.Vagas.AplicaFada);
        doNascido.Vagas.Fada.Should().BeSameAs(declarada.Vagas.Fada);
    }

    private static void ConferirExigenciasColetaEDivulgacao(ConfiguracaoDeclarada declarada, ConfiguracaoDeclarada doNascido)
    {
        doNascido.Exigencias.DocumentosExigidos.Should().Equal(declarada.Exigencias.DocumentosExigidos);
        doNascido.Coleta.Formularios.Should().Equal(declarada.Coleta.Formularios);
        doNascido.Coleta.Campos.Should().Equal(declarada.Coleta.Campos);
        doNascido.DivulgacaoETaxa.ConfiguracaoTaxaInscricao.Should().BeSameAs(declarada.DivulgacaoETaxa.ConfiguracaoTaxaInscricao);
        doNascido.ProvaPresencial.Should().Be(declarada.ProvaPresencial);
        doNascido.ImportacaoDoResultado.Should().Be(declarada.ImportacaoDoResultado);
    }

    [Fact(DisplayName = "As partes que entram ficam ligadas ao id do processo nascido")]
    public void Nascer_LigaAsPartesAoNovoId()
    {
        Guid id = Guid.CreateVersion7();

        ProcessoSeletivo nascido = ProcessoSeletivo.NascerDoDocumentoDoRascunho(id, Guid.CreateVersion7(), ProcessoConformeFactory.Criar().Declaracao());

        nascido.CronogramaFases.Should().NotBeEmpty().And.OnlyContain(fase => fase.ProcessoSeletivoId == id);
        nascido.Formularios.Should().NotBeEmpty().And.OnlyContain(formulario => formulario.ProcessoSeletivoId == id);
        nascido.Classificacao!.ProcessoSeletivoId.Should().Be(id);
    }

    [Fact(DisplayName = "O processo nascido não carrega eventos de domínio nem situação publicada")]
    public void Nascer_NaoPublicaNada()
    {
        ProcessoSeletivo nascido = ProcessoSeletivo.NascerDoDocumentoDoRascunho(Guid.CreateVersion7(), Guid.CreateVersion7(), ProcessoConformeFactory.Criar().Declaracao());

        nascido.DomainEvents.Should().BeEmpty();
        nascido.MutacaoBloqueada().Should().BeNull();
    }

    [Fact(DisplayName = "A configuração ausente é defeito de quem chama")]
    public void Nascer_SemConfiguracao_Lanca()
    {
        Action nascer = () => ProcessoSeletivo.NascerDoDocumentoDoRascunho(Guid.CreateVersion7(), Guid.CreateVersion7(), null!);

        nascer.Should().Throw<ArgumentNullException>();
    }

    [Fact(DisplayName = "A configuração com a origem do documento guarda a origem e mantém todas as partes")]
    public void ComOrigemDoDocumento_GuardaAOrigemEMantemAsPartes()
    {
        ConfiguracaoDeclarada declarada = ProcessoConformeFactory.Criar().Declaracao();
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([]);

        ConfiguracaoDeclarada comOrigem = declarada.ComOrigemDoDocumento(origem);

        comOrigem.Origem.Should().BeSameAs(origem);
        comOrigem.Identidade.Should().BeSameAs(declarada.Identidade);
        comOrigem.Avaliacao.Should().BeSameAs(declarada.Avaliacao);
        comOrigem.Coleta.Should().BeSameAs(declarada.Coleta);
        comOrigem.CadastroDeReserva.Should().BeSameAs(declarada.CadastroDeReserva);
        comOrigem.MotivosDeDecisao.Should().Equal(declarada.MotivosDeDecisao);
    }
}
