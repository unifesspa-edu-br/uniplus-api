namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class FormulariosDasRespostasDaVersaoTests
{
    [Fact]
    public void Admitidas_DoisFormularios_IdentificaProdutorDeCadaDado()
    {
        FormulariosDasRespostas formularios = ContextoDaVersaoFixadaResolver.Admitidas(Configuracao()).Formularios;
        formularios.FormularioDoDado("NOME").Should().Be("INSCRICAO");
        formularios.FormularioDoDado("DATA_NASCIMENTO").Should().Be("COMPLEMENTO_DA_INSCRICAO");
    }

    [Fact]
    public void Admitidas_FormularioFacultativo_IgnoraSeusDados()
    {
        FormulariosDasRespostas formularios = ContextoDaVersaoFixadaResolver.Admitidas(Configuracao()).Formularios;
        formularios.FormularioDoDado("RENDA").Should().BeNull();
        formularios.FaseDoFormulario("SOLICITACAO_DE_ISENCAO").Should().BeNull();
    }

    [Fact]
    public void Admitidas_DadoCalculado_UsaFormularioDonoCongeladoNaVersao()
    {
        ConfiguracaoPublicada baseDaVersao = Configuracao();
        ConfiguracaoPublicada configuracao = new(baseDaVersao.Cronograma, baseDaVersao.Avaliacao, baseDaVersao.Vagas, baseDaVersao.Exigencias,
            baseDaVersao.Coleta, baseDaVersao.DivulgacaoETaxa, null)
        {
            DonosDosDadosCalculados = [new("FAIXA_ETARIA", "COMPLEMENTO_DA_INSCRICAO")],
        };
        FormulariosDasRespostas formularios = ContextoDaVersaoFixadaResolver.Admitidas(configuracao).Formularios;
        formularios.FormularioDoDado("FAIXA_ETARIA").Should().Be("COMPLEMENTO_DA_INSCRICAO");
        formularios.FormularioDoDado("UF_RESIDENCIA").Should().BeNull();
    }

    [Fact]
    public void Admitidas_FormulariosObrigatorios_IncluiFaseMesmoSemDados()
    {
        ConfiguracaoPublicada configuracao = FormularioDaInscricaoDeTeste.ConfiguracaoCom(new FormularioDaInscricaoDeTeste("INSCRICAO", true, [], []));
        FormulariosDasRespostas formularios = ContextoDaVersaoFixadaResolver.Admitidas(configuracao).Formularios;
        formularios.FaseDoFormulario("INSCRICAO").Should().Be(configuracao.Cronograma.CronogramaFases.Single(f => f.Id == configuracao.Coleta.Formularios[0].FaseId).Chave.Valor);
    }

    [Fact]
    public void Admitidas_Grupo_IdentificaSeuFormulario()
    {
        FormulariosDasRespostas formularios = ContextoDaVersaoFixadaResolver.Admitidas(ConfiguracaoComGrupo()).Formularios;
        formularios.FormularioDoGrupo("FAMILIA").Should().Be("INSCRICAO");
    }

    [Fact]
    public void Admitidas_SubitemDoGrupo_NaoEUmDadoDeNivelSuperior()
    {
        FormulariosDasRespostas formularios = ContextoDaVersaoFixadaResolver.Admitidas(ConfiguracaoComGrupo()).Formularios;
        formularios.FormularioDoDado("PARENTESCO").Should().BeNull();
    }

    [Fact]
    public void Admitidas_DadoEmDoisFormularios_ConservaPrimeiroProdutor()
    {
        ConfiguracaoPublicada configuracao = FormularioDaInscricaoDeTeste.ConfiguracaoCom(
            new("INSCRICAO", true, ["NOME"], []), new("COMPLEMENTO_DA_INSCRICAO", true, ["NOME"], []));
        FormulariosDasRespostas formularios = ContextoDaVersaoFixadaResolver.Admitidas(configuracao).Formularios;
        formularios.FormularioDoDado("NOME").Should().Be("INSCRICAO");
    }

    private static ConfiguracaoPublicada Configuracao() => FormularioDaInscricaoDeTeste.ConfiguracaoCom(
        new("INSCRICAO", true, ["NOME"], []), new("COMPLEMENTO_DA_INSCRICAO", true, ["DATA_NASCIMENTO"], []),
        new("SOLICITACAO_DE_ISENCAO", false, ["RENDA"], []));

    private static ConfiguracaoPublicada ConfiguracaoComGrupo()
    {
        ConfiguracaoPublicada baseDaVersao = Configuracao();
        FormularioProcesso formulario = baseDaVersao.Coleta.Formularios.Single(f => f.Codigo.Valor == "INSCRICAO");
        DadoColetado campo = DadoColetadoDeTeste.Coletando("PARENTESCO", 0).NoFormulario(formulario).Construir();
        GrupoColetado grupo = GrupoColetadoDeTeste.Agrupando("FAMILIA", 0).NoFormulario(formulario).ComCampos(campo).Construir();
        ColetaDeclarada coleta = new([.. baseDaVersao.Coleta.Campos, .. grupo.Subitens], [grupo], baseDaVersao.Coleta.Formularios,
            baseDaVersao.Coleta.TermosExigidos, [], [], null);
        return new(baseDaVersao.Cronograma, baseDaVersao.Avaliacao, baseDaVersao.Vagas, baseDaVersao.Exigencias, coleta, baseDaVersao.DivulgacaoETaxa, null);
    }
}
