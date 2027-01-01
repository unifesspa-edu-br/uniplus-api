namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaEliminacaoRestrita;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDaPublicacaoDoProcessoSeletivo;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosFormulariosComConsequencia;

public sealed class EliminacaoDoProcessoRestritaTests
{
    private const string PorModalidade = CodigosDeAvisoDeConformidade.EliminacaoRestritaAModalidade;
    private const string PeloAcrescimoAviso = CodigosDeAvisoDeConformidade.EliminacaoRestritaAoAcrescimo;

    [Fact]
    public void Publicar_ExigenciaSoDeCotaQueElimina_AvisaENaoImpede()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        ContagemDePrazosDeTeste.DeclararConvencao(processo);
        FormularioDoRecursoDeTeste.Definir(processo, processo.CronogramaFases.Single().Id);
        Definir(processo, Documento(Exigencia(processo, Modalidade("LB_PPI"))));

        IReadOnlyList<AvisoConformidade> avisos = ChecklistDeConformidade.AvaliarAvisos(
            processo.Declaracao(), new NomesDosTiposDeAto(new Dictionary<string, string>()), DadosDeModalidadeDeTeste.DoCatalogo);
        Result<VersaoConfiguracao> resultado = processo.Publicar(CenarioDoEdital());

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        avisos.Should().ContainSingle(aviso => aviso.Codigo == PorModalidade).Which.Should().BeEquivalentTo(new AvisoConformidade(
            PorModalidade,
            DimensaoConformidade.ExigenciasDocumentais,
            "A exigência \"Laudo médico\" elimina do processo, mas só é pedida em algumas modalidades. Confira se o edital prevê a eliminação ou só a perda da vaga reservada."));
    }

    [Fact]
    public void PublicarERetificar_ComAvisoDeEliminacaoRestrita_SaoAceitas()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        ContagemDePrazosDeTeste.DeclararConvencao(processo);
        FormularioDoRecursoDeTeste.Definir(processo, processo.CronogramaFases.Single().Id);
        Definir(processo, Documento(Exigencia(processo, Modalidade("LB_PPI"))));

        ConferirAvisoDaModalidade(processo);
        Result<VersaoConfiguracao> publicacao = processo.Publicar(CenarioDoEdital());
        publicacao.IsSuccess.Should().BeTrue(publicacao.Error?.Message);

        ConferirAvisoDaModalidade(processo);
        Result<VersaoConfiguracao> retificacao = processo.Retificar(CenarioDoEdital(), publicacao.Value!, "Correção do prazo");
        retificacao.IsSuccess.Should().BeTrue(retificacao.Error?.Message);
    }

    [Fact]
    public void Avisos_ExigenciaPedidaTambemNaAmpla_NaoAvisa()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        Definir(processo, Documento(Exigencia(processo, Modalidade("AC"))));

        Avisos(processo).Should().BeEmpty();
    }

    [Fact]
    public void Avisos_ExigenciaPedidaDeTodosComEliminacao_NaoAvisa()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        Definir(processo, Documento(ExigenciaPedidaDeTodos(processo)));

        ExigenciaUnica(processo, Aplicabilidade.Geral, ConsequenciaDoDescumprimento.EliminaDoProcesso).Condicoes.Should().BeEmpty();
        Avisos(processo).Should().BeEmpty();
    }

    [Fact]
    public void Avisos_ExigenciaQueSoRetiraAModalidade_NaoAvisa()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        Definir(processo, Documento(ExigenciaComConsequencia(processo, "RETIRA_A_MODALIDADE", Modalidade("LB_PPI"))));

        DocumentoExigido exigencia = ExigenciaUnica(processo, Aplicabilidade.Condicional, ConsequenciaDoDescumprimento.RetiraAModalidade);
        exigencia.Condicoes.Should().ContainSingle().Which.Valor.GetString().Should().Be("LB_PPI");
        Avisos(processo).Should().BeEmpty();
    }

    [Fact]
    public void Avisos_ExigenciaQueSoRetiraOAcrescimo_NaoAvisa()
    {
        ProcessoSeletivo processo = ProcessoComAcrescimo();
        Definir(processo, Documento(ExigenciaComConsequencia(processo, "RETIRA_O_ACRESCIMO", PeloAcrescimo(true))));

        DocumentoExigido exigencia = ExigenciaUnica(processo, Aplicabilidade.Condicional, ConsequenciaDoDescumprimento.RetiraOAcrescimo);
        exigencia.Condicoes.Should().ContainSingle().Which.Valor.GetBoolean().Should().BeTrue();
        Avisos(processo).Should().BeEmpty();
    }

    [Fact]
    public void Avisos_OfertaSemAmpla_NaoAvisa()
    {
        ProcessoSeletivo processo = ProcessoComCota();
        ConsequenciasDaRetiradaDaModalidadeTests.RetirarAmplaDaOferta(processo);
        Definir(processo, Documento(Exigencia(processo, Modalidade("OUTRA"))));

        Avisos(processo).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Avisos_PedidaSoPeloAcrescimo_AvisaPeloAcrescimo(bool valorExigidoDoDado)
    {
        ProcessoSeletivo processo = ProcessoComAcrescimo();
        Definir(processo, Documento(Exigencia(processo, PeloAcrescimo(valorExigidoDoDado))));

        Avisos(processo).Select(static aviso => aviso.Codigo).Should().Equal(valorExigidoDoDado ? [PeloAcrescimoAviso] : []);
    }

    [Fact]
    public void Avisos_UmaAlternativaSemODadoDoAcrescimo_NaoAvisa()
    {
        ProcessoSeletivo processo = ProcessoComAcrescimo();
        Definir(processo, Documento(Exigencia(processo, PeloAcrescimo(true), Modalidade("AC", alternativa: 1))));

        Avisos(processo).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Avisos_GrupoSoDeItensPeloAcrescimo_AvisaPeloGrupo(bool todosPeloAcrescimo)
    {
        ProcessoSeletivo processo = ProcessoComAcrescimo();
        DocumentoExigido primeiro = ItemDoGrupo(processo, PeloAcrescimo(true));
        DocumentoExigido segundo = ItemDoGrupo(processo, todosPeloAcrescimo ? PeloAcrescimo(true) : Modalidade("AC"));
        Definir(processo, Grupo(primeiro, segundo));

        Avisos(processo).Select(static aviso => aviso.Mensagem).Should().Equal(todosPeloAcrescimo
            ? [$"O grupo dos documentos \"Laudo médico\" ({primeiro.Chave}) e \"Laudo médico\" ({segundo.Chave}) elimina do processo, mas só é pedido a quem solicitou o acréscimo. Confira se o edital prevê a eliminação ou só a perda do acréscimo."]
            : []);
    }

    [Theory]
    [InlineData("LB_PPI", true)]
    [InlineData("AC", false)]
    public void Avisos_FormularioDaHabilitacao_ConfereOQueOsDocumentosDeleAlcancam(string modalidade, bool avisa)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, ConsequenciaDoDescumprimento.EliminaDoProcesso);
        ExigirNoFormulario(processo, PapelDoFormularioDeTeste.Habilitacao, modalidade);
        FormularioProcesso formulario = processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!;

        Avisos(processo).Select(static aviso => aviso.Mensagem).Should().Equal(avisa
            ? [$"A falta de envio do formulário \"{formulario.Titulo ?? formulario.Codigo.Valor}\" elimina do processo, mas os documentos dele só são pedidos em algumas modalidades. Confira se o edital prevê a eliminação ou só a perda da vaga reservada."]
            : []);
    }

    [Theory]
    [InlineData("LB_PPI", true)]
    [InlineData("AC", false)]
    public void Avisos_BancaDaEtapa_ConfereOQueElaAnalisa(string modalidade, bool avisa)
    {
        ProcessoSeletivo processo = ProcessoComBancaQueElimina(modalidade);

        Avisos(processo).Select(static aviso => aviso.Codigo).Should().Equal(avisa ? [PorModalidade] : []);
    }

    [Fact]
    public void Avisos_ParteQueCabeNosDoisCasos_GeraSoODaModalidade()
    {
        ProcessoSeletivo processo = ProcessoComAcrescimo();
        DocumentoExigido sozinha = Exigencia(processo, Modalidade("LB_PPI"), PeloAcrescimo(true));
        DocumentoExigido primeiro = ItemDoGrupo(processo, Modalidade("LB_PPI"), PeloAcrescimo(true));
        DocumentoExigido segundo = ItemDoGrupo(processo, Modalidade("LB_PPI"), PeloAcrescimo(true));
        Definir(processo, Documento(sozinha), Grupo(primeiro, segundo));

        Avisos(processo).Select(static aviso => aviso.Codigo).Should().Equal(PorModalidade, PorModalidade);
    }
}
