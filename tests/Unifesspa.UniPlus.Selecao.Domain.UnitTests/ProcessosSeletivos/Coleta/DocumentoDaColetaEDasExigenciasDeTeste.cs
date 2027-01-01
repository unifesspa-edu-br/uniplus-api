namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

/// <summary>
/// O documento com formulários e exigências que passa pela leitura real e vira a configuração com a origem, para os testes que
/// provam o ponteiro da recusa: a fase de inscrição coleta inscrição e o processo recebe o resultado de fora.
/// </summary>
internal static class DocumentoDaColetaEDasExigenciasDeTeste
{
    internal const string FaseDeInscricao = "inscricao";
    internal const string TempoDeResidencia = "TEMPO_DE_RESIDENCIA";
    internal const string ParticipouDeProgramaSocial = "PARTICIPOU_DE_PROGRAMA_SOCIAL";

    internal static ConfiguracaoDeclarada LerConfiguracao(params FormularioNoDocumento[] formularios) => LerConfiguracao(formularios, null);

    internal static ConfiguracaoDeclarada LerConfiguracao(FormularioNoDocumento[] formularios, ExigenciasNoDocumento? exigencias) =>
        LerConfiguracao(ConfiguracaoLidaDeTeste.DocumentoComMotivos() with { Formularios = formularios, Exigencias = exigencias });

    internal static ConfiguracaoDeclarada LerConfiguracao(DeclaracoesDoDocumento declaracoes) =>
        ConfiguracaoLida.Ler(declaracoes, Cadastros(), ConfiguracaoLidaDeTeste.NumeroDaVersao, ConfiguracaoLidaDeTeste.LimiteDeMunicipios).Configuracao;

    private static CadastrosCitadosNoDocumento Cadastros()
    {
        CadastrosCitadosNoDocumento dasFases = ConfiguracaoLidaDeTeste.CadastrosDaConfiguracaoLida();

        return new(LidoEm)
        {
            Unidades = dasFases.Unidades,
            TiposDeProcesso = dasFases.TiposDeProcesso,
            TiposFase = TiposFase(),
            CategoriasDeDocumento = dasFases.CategoriasDeDocumento,
            Localidades = dasFases.Localidades,
            TiposDeBanca = dasFases.TiposDeBanca,
            TiposDeEtapa = dasFases.TiposDeEtapa,
            VagasEExigencias = ExigenciasLidasDeTeste.CadastrosDasExigencias().VagasEExigencias,
            Catalogo = dasFases.Catalogo with { DadosDoCandidato = DadosDoCandidato() },
        };
    }

    private static Dictionary<string, DadoDoCandidatoCitado> DadosDoCandidato() => new(ColetaLidaDeTeste.CadastrosDaColeta().Catalogo.DadosDoCandidato)
    {
        [TempoDeResidencia] = ColetaLidaDeTeste.Dado(TempoDeResidencia, TipoDoDado.Numerico),
        [ParticipouDeProgramaSocial] = ColetaLidaDeTeste.Dado(ParticipouDeProgramaSocial, TipoDoDado.SimOuNao),
    };

    private static Dictionary<string, OrigemDoTipoDeFase> TiposFase() => new()
    {
        ["INSCRICAO"] = Fase("INSCRICAO", coletaInscricao: true),
        ["RECURSO"] = Fase("RECURSO", coletaInscricao: false),
        ["RESULTADO"] = Fase("RESULTADO", coletaInscricao: false),
    };

    private static OrigemDoTipoDeFase Fase(string codigo, bool coletaInscricao) =>
        OrigensDoTipoDeFaseDeTeste.Da(
            Guid.CreateVersion7(), codigo, OrigemDataFase.NaExecucao, agrupaEtapas: false, permitePedidoDeReenvio: false, coletaInscricao, coletaSolicitacaoIsencao: false);
}
