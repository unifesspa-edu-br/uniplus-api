namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

/// <summary>Códigos de recusa da identificação das bancas, da regra de deliberação delas e da banca que o recurso exige.</summary>
public static class BancaErrorCodes
{
    public const string VotacaoNaoSeAplica = "Banca.VotacaoNaoSeAplica";
    public const string FormaDeAtribuicaoObrigatoria = "Banca.FormaDeAtribuicaoObrigatoria";
    public const string BancaQueJulgaORecursoNaoSeAplica = "Banca.BancaQueJulgaORecursoNaoSeAplica";
    public const string BancaQueJulgaORecursoDivergente = "Banca.BancaQueJulgaORecursoDivergente";
    public const string CriteriosDeAtribuicaoDoRecursoDiferentes = "Banca.CriteriosDeAtribuicaoDoRecursoDiferentes";
    public const string QuemAvaliouComImpedimento = "Banca.QuemAvaliouComImpedimento";
    public const string QuemAvaliouComOutraBanca = "Banca.QuemAvaliouComOutraBanca";
    public const string CriterioDeAtribuicaoDoRecursoNaoSeAplica = "Banca.CriterioDeAtribuicaoDoRecursoNaoSeAplica";
    public const string RedesignacaoDeRecursoNaoSeAplica = "Banca.RedesignacaoDeRecursoNaoSeAplica";
    public const string QuemAvaliouSemDecisaoDeUmaPessoa = "Banca.QuemAvaliouSemDecisaoDeUmaPessoa";
    public const string PapelIncompativelComEtapaDeConferencia = "Banca.PapelIncompativelComEtapaDeConferencia";
    public const string LimiteDeCadastrosInvalido = "Banca.LimiteDeCadastrosInvalido";
    public const string FormaDeAtribuicaoInvalida = "Banca.FormaDeAtribuicaoInvalida";
    public const string NaoPermiteAssumir = "Banca.NaoPermiteAssumir";
    public const string CriterioDeAtribuicaoDoRecursoInvalido = "Banca.CriterioDeAtribuicaoDoRecursoInvalido";
    public const string BancaQueJulgaORecursoInvalida = "Banca.BancaQueJulgaORecursoInvalida";
    public const string FormaDaSessaoIncoerente = "Banca.FormaDaSessaoIncoerente";
    public const string LiberacaoDaDeclaracaoIncoerente = "Banca.LiberacaoDaDeclaracaoIncoerente";
    public const string ConsequenciaDaAusenciaInvalida = "Banca.ConsequenciaDaAusenciaInvalida";
    public const string ConsequenciaDaAusenciaSoEmBancaQueAvaliaOMerito = "Banca.ConsequenciaDaAusenciaSoEmBancaQueAvaliaOMerito";
    public const string ModoDeDeliberacaoInvalido = "Banca.ModoDeDeliberacaoInvalido";
    public const string FaixaDeIntegrantesInvalida = "Banca.FaixaDeIntegrantesInvalida";
    public const string IntegrantesExatosComFaixa = "Banca.IntegrantesExatosComFaixa";
    public const string FaixaExigeAtoIndividualSemVotacao = "Banca.FaixaExigeAtoIndividualSemVotacao";
    public const string IntegrantesInvalidos = "Banca.IntegrantesInvalidos";
    public const string SuplentesInvalidos = "Banca.SuplentesInvalidos";
    public const string QuorumForaDoIntervalo = "Banca.QuorumForaDoIntervalo";
    public const string QuorumIncoerente = "Banca.QuorumIncoerente";
    public const string CriterioObrigatorio = "Banca.CriterioObrigatorio";
    public const string EncerramentoObrigatorio = "Banca.EncerramentoObrigatorio";
    public const string DesempateObrigatorio = "Banca.DesempateObrigatorio";
    public const string DesempateNaoSeAplica = "Banca.DesempateNaoSeAplica";
    public const string SemUnanimidadeObrigatoria = "Banca.SemUnanimidadeObrigatoria";
    public const string SemUnanimidadeNaoSeAplica = "Banca.SemUnanimidadeNaoSeAplica";
    public const string VotacaoDoRecursoIncompleta = "Banca.VotacaoDoRecursoIncompleta";
    public const string RegraDeDeliberacaoObrigatoria = "Banca.RegraDeDeliberacaoObrigatoria";
    public const string IntegrantesAbaixoDoMinimo = "Banca.IntegrantesAbaixoDoMinimo";
    public const string CandidatosAtendidosEmBancaDeRecursos = "Banca.CandidatosAtendidosEmBancaDeRecursos";
    public const string TipoNaoAdmiteInstanciaSuperior = "Banca.TipoNaoAdmiteInstanciaSuperior";
    public const string FaseSemBancaDaSegundaInstancia = "Banca.FaseSemBancaDaSegundaInstancia";
    public const string EtapaSemBancaDaSegundaInstancia = "Banca.EtapaSemBancaDaSegundaInstancia";
    public const string FaseComBancaDaSegundaInstanciaSemRecursoParaJulgar = "Banca.FaseComBancaDaSegundaInstanciaSemRecursoParaJulgar";
    public const string EtapaComBancaDaSegundaInstanciaSemRecursoParaJulgar = "Banca.EtapaComBancaDaSegundaInstanciaSemRecursoParaJulgar";
    public const string FaseComMaisDeUmaBancaDaSegundaInstancia = "Banca.FaseComMaisDeUmaBancaDaSegundaInstancia";
    public const string EtapaComMaisDeUmaBancaDaSegundaInstancia = "Banca.EtapaComMaisDeUmaBancaDaSegundaInstancia";
    public const string ModalidadeDaConvocacaoObrigatoria = "Banca.ModalidadeDaConvocacaoObrigatoria";
    public const string ModalidadeDaConvocacaoDesconhecida = "Banca.ModalidadeDaConvocacaoDesconhecida";
    public const string ModalidadeDaConvocacaoRepetida = "Banca.ModalidadeDaConvocacaoRepetida";
    public const string CompetenciasSobrepostas = "Banca.CompetenciasSobrepostas";
    public const string ModalidadeForaDoPublico = "Banca.ModalidadeForaDoPublico";
    public const string ModalidadeSemAtendimento = "Banca.ModalidadeSemAtendimento";
    public const string IdDuplicado = "Banca.IdDuplicado";
    public const string RecursoSemBanca = "Cronograma.RecursoSemBanca";
}
