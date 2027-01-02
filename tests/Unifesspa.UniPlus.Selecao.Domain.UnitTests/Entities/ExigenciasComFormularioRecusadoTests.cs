namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ApoioDosDocumentosExigidosDoProcessoSeletivo;

public sealed class ExigenciasComFormularioRecusadoTests
{
    [Fact]
    public void Conferir_FormularioRecusadoEOutroAusente_RecusaSomenteOAusente()
    {
        FaseCronograma fase = FaseQueResponde(1, "INSCRICAO", inscricao: true, isencao: true);
        ProcessoSeletivo processo = ProcessoComFases(fase);
        DefinirRegrasDeDocumento(processo, Exigencia(fase.Id, papel: PapelDoFormularioDeTeste.Inscricao),
            Exigencia(fase.Id, papel: PapelDoFormularioDeTeste.IsencaoTaxa)).IsSuccess.Should().BeTrue();
        string codigo = FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao).Valor;
        OrigemNoDocumento origem = OrigemNoDocumento.Reunir(
        [
            OrigemNoDocumento.SoComPartesRecusadas([new("formularios", codigo, 0, new FieldError("/formularios/0/faseChave", new DomainError("teste", "Recusado")))]),
            OrigemNoDocumento.DasPartesNaoAdotadas([], [codigo], []),
        ]);
        ConfiguracaoDeclarada configuracao = processo.Declaracao().ComOrigemDoDocumento(origem);
        CausasQueImpedemCongelar.De(configuracao, CadastrosDeTeste.Para(processo))
            .Where(static causa => causa.Error.Code == FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente)
            .Select(static causa => causa.Field).Should().Equal("exigencias[1].momento.formularioCodigo");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Conferir_FormularioRecusadoSemCodigo_NaoAfirmaInexistenciaDoFormularioCitado(string? codigoRecusado)
    {
        (ConfiguracaoDeclarada configuracao, ProcessoSeletivo processo) = ComFormularioRecusado(codigoRecusado, PapelDoFormularioDeTeste.IsencaoTaxa);
        CausasQueImpedemCongelar.De(configuracao, CadastrosDeTeste.Para(processo))
            .Where(static causa => causa.Error.Code == FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente)
            .Select(static causa => causa.Field).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FormularioRecusadoCitadoPelaExigencia_NaoAfirmaInexistencia()
    {
        (ConfiguracaoDeclarada configuracao, ProcessoSeletivo processo) =
            ComFormularioRecusado(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao).Valor, PapelDoFormularioDeTeste.Inscricao);
        CausasQueImpedemCongelar.De(configuracao, CadastrosDeTeste.Para(processo))
            .Where(static causa => causa.Error.Code == FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente)
            .Select(static causa => causa.Field).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FormularioRecusadoDeOutroCodigo_AfirmaAInexistenciaDoFormularioCitado()
    {
        (ConfiguracaoDeclarada configuracao, ProcessoSeletivo processo) =
            ComFormularioRecusado(FormularioDeTeste.CodigoDoPapel(PapelDoFormularioDeTeste.Inscricao).Valor, PapelDoFormularioDeTeste.IsencaoTaxa);
        CausasQueImpedemCongelar.De(configuracao, CadastrosDeTeste.Para(processo))
            .Where(static causa => causa.Error.Code == FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente)
            .Select(static causa => causa.Field).Should().Equal("exigencias[0].momento.formularioCodigo");
    }

    [Fact]
    public void Conferir_FormularioRecusadoComCodigoForaDoFormato_AfirmaAInexistenciaDoFormularioCitado()
    {
        (ConfiguracaoDeclarada configuracao, ProcessoSeletivo processo) =
            ComFormularioRecusado("recurso-1", PapelDoFormularioDeTeste.IsencaoTaxa, CodigoForaDoFormato);
        CausasQueImpedemCongelar.De(configuracao, CadastrosDeTeste.Para(processo))
            .Where(static causa => causa.Error.Code == FormulariosDeclaradosErrorCodes.ExigenciaEmFormularioInexistente)
            .Select(static causa => causa.Field).Should().Equal("exigencias[0].momento.formularioCodigo");
    }

    // A leitura recusa o formulário e guarda a causa na lista dos formulários, com o código como veio; o código com texto vai para as não adotadas.
    private static (ConfiguracaoDeclarada Configuracao, ProcessoSeletivo Processo) ComFormularioRecusado(
        string? codigoRecusado, PapelDoFormularioDeTeste papelCitado, FieldError? recusa = null)
    {
        FaseCronograma fase = FaseQueResponde(1, "INSCRICAO", inscricao: true, isencao: true);
        ProcessoSeletivo processo = ProcessoComFases(fase);
        DefinirRegrasDeDocumento(processo, Exigencia(fase.Id, papel: papelCitado)).IsSuccess.Should().BeTrue();
        OrigemNoDocumento origem = OrigemNoDocumento.Reunir(
        [
            OrigemNoDocumento.SoComPartesRecusadas([new("formularios", codigoRecusado, 0, recusa ?? RecusaDeTitulo)]),
            OrigemNoDocumento.DasPartesNaoAdotadas([], string.IsNullOrWhiteSpace(codigoRecusado) ? [] : [codigoRecusado], []),
        ]);
        return (processo.Declaracao().ComOrigemDoDocumento(origem), processo);
    }

    private static readonly FieldError RecusaDeTitulo = new("/formularios/0/titulo",
        new DomainError(EstruturaFormularioErrorCodes.TituloTamanho, "O título do formulário excede o tamanho máximo."));

    private static readonly FieldError CodigoForaDoFormato = new("/formularios/0/codigo",
        new DomainError(CodigoDoFormularioErrorCodes.FormatoInvalido, "O código do formulário está fora do formato."));
}
