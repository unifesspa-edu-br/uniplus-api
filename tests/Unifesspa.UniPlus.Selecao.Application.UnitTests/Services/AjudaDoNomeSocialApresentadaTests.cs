namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AjudaDoNomeSocialApresentadaTests
{
    [Fact]
    public void Projetar_InscricaoCongelada_ApresentaOrientacoes()
    {
        FormularioApresentado formulario = CenarioDeAjudaDoNomeSocial.Projetar(inscricao: true);
        CampoApresentado pergunta = formulario.Coleta.Itens.Single(static i => i.DadoCodigo == "DESEJA_NOME_SOCIAL");
        pergunta.Apresentacao.Ajuda.Should().Be("Nome social é o nome pelo qual a pessoa travesti ou transexual se identifica e é reconhecida socialmente (Decreto nº 8.727/2016). Não é apelido. Selecione “Não” se esse não for o seu caso.");
        pergunta.AjudaDaOpcaoSim.Should().Be("Confirmo que sou uma pessoa travesti ou transexual, identificada e reconhecida socialmente assim.");
        pergunta.ValoresSelecionaveis.Should().BeNull();
        formulario.Coleta.Itens.Single(static i => i.DadoCodigo == "NOME_SOCIAL").Apresentacao.Ajuda.Should().Be(
            ConjuntoBasicoDaInscricao.Itens.Single(static i => i.DadoCodigo == "NOME_SOCIAL").Apresentacao!.Ajuda);
        formulario.Coleta.Itens.Single(static i => i.DadoCodigo == "CERTIFICADO").AjudaDaOpcaoSim.Should().BeNull();
    }

    [Fact]
    public void Projetar_OutraFase_MantemAjudaGravada()
    {
        CampoApresentado pergunta = CenarioDeAjudaDoNomeSocial.Projetar(inscricao: false).Coleta.Itens
            .Single(static i => i.DadoCodigo == "DESEJA_NOME_SOCIAL");
        pergunta.Apresentacao.Ajuda.Should().Be("Ajuda gravada.");
        pergunta.AjudaDaOpcaoSim.Should().BeNull();
        pergunta.ValoresSelecionaveis.Should().BeNull();
    }
}

internal static class CenarioDeAjudaDoNomeSocial
{
    public static FormularioApresentado Projetar(bool inscricao)
    {
        ProcessoSeletivo estrutura = ProcessoSeletivoConformeBuilder.Criar("Processo de teste", out Guid faseInscricao);
        FaseCronograma outraFase = HomologacaoDasInscricoesDeTeste.FaseQueHomologaComRecurso(2, codigo: "HABILITACAO");
        FaseCronograma[] fases = [.. estrutura.CronogramaFases, outraFase];
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(fases);
        FormularioProcesso formulario = Formulario(cronograma, inscricao ? faseInscricao : outraFase.Id);
        DadoColetado[] dados = [Campo("DESEJA_NOME_SOCIAL", 0, TipoDeCampo.SimOuNao, formulario, inscricao ? null : "Ajuda gravada."),
            Campo("NOME_SOCIAL", 1, TipoDeCampo.Texto, formulario, null), Campo("CERTIFICADO", 2, TipoDeCampo.SimOuNao, formulario, null)];
        ConfiguracaoPublicada configuracao = Configuracao(estrutura, fases, formulario, dados);
        EnvelopeReidratado envelope = new(configuracao, DadosEdital.Criar("001/2026", new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new(2026, 1, 31, 0, 0, 0, TimeSpan.Zero), Guid.CreateVersion7()).Value!, new string('a', 64), "America/Sao_Paulo", null, null, new DadosDeCatalogoDaConfiguracaoPublicada());
        return ProjecaoDoFormularioApresentado.Projetar(formulario.Codigo, DefinicaoAvaliavelDoProcesso.DoCongelado(envelope).Value!,
            configuracao.Coleta, cronograma, [])!;
    }

    private static FormularioProcesso Formulario(CronogramaDoProcesso cronograma, Guid faseId)
    {
        Unifesspa.UniPlus.Kernel.Results.Result<FormularioProcesso> resultado = FormularioProcesso.Criar(
        new FormularioDeclarado(CodigoDoFormulario.Criar("FORMULARIO").Value!, faseId, true), cronograma, null,
        [PaginaDoFormulario.Criar(new("DADOS", 0, TipoPaginaFormulario.Secao, null), "Dados", null, null).Value!,
         PaginaDoFormulario.Criar(new("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão", null, null).Value!]);
        resultado.IsSuccess.Should().BeTrue(string.Join(", ", resultado.Errors.Select(static e => e.Error.Message)));
        return resultado.Value!;
    }

    private static DadoColetado Campo(string codigo, int ordem, TipoDeCampo tipo, FormularioProcesso formulario, string? ajuda) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).DoTipo(tipo).ComFormato(tipo == TipoDeCampo.Texto ? "NOME_PESSOA" : null).ComAjuda(ajuda).ComObrigatoriedade(Obrigatoriedade.Sempre)
            .NaSecao("DADOS").Construir().NoFormulario(formulario);

    private static ConfiguracaoPublicada Configuracao(ProcessoSeletivo estrutura, FaseCronograma[] fases, FormularioProcesso formulario, DadoColetado[] dados) =>
        new(new CronogramaDeclarado(ConfiguracaoPublicadaDeTeste.Localidade, null, [.. fases]),
            new AvaliacaoDeclarada([.. estrutura.Etapas], [.. estrutura.CriteriosDesempate], estrutura.Classificacao!),
            new VagasDeclaradas([.. estrutura.DistribuicaoVagas], new(1, false), estrutura.Fada is not null, estrutura.Fada, null, estrutura.AtendimentoEspecializado!),
            new ExigenciasDeclaradas([.. estrutura.DocumentosExigidos], []),
            new ColetaDeclarada(ConfiguracaoPublicadaDeTeste.CamposDaColeta(dados, []), [], [formulario], [], [], [], null),
            new DivulgacaoETaxaDeclaradas(null, null), null);
}
