namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ReservaDeVagasDeTeste;

/// <summary>
/// As modalidades em que o candidato concorre, pelas regras de aplicabilidade das modalidades
/// ofertadas (UNI-REQ-0076), com a opção pelas cotas da lei e o egresso de escola pública derivado
/// da origem escolar (UNI-REQ-0148): o que se aplica, o que falta responder e o que a avaliação diz
/// quando a configuração não deriva a modalidade.
/// </summary>
public sealed class AvaliacaoDaInscricaoTests
{
    [Fact(DisplayName = "Egresso de escola pública que opta pelas cotas de renda e PPI concorre a AC, LI_EP, LB_EP, LI_PPI e LB_PPI")]
    public void EgressoComCotasDeRendaEPpi_ConcorreAsModalidadesDaLei()
    {
        ModalidadesDeConcorrencia modalidades = Avaliar(Configuracao(derivaModalidade: true), Respostas(
            ondeCursou: OrigemEscolar.SomentePublica, pcd: false, ep: true, ppi: true, q: false, renda: true)).Modalidades;

        modalidades.Derivada.Should().BeTrue();
        modalidades.Situacao.Should().Be(SituacaoDasModalidades.Concorre);
        modalidades.Itens.Select(static m => m.Codigo).Should().Equal("AC", "LB_EP", "LB_PPI", "LI_EP", "LI_PPI");
        modalidades.Itens.Single(static m => m.Codigo == "LB_PPI").Nome.Should().Be("Nome de LB_PPI");
        modalidades.Pendencias.Should().BeEmpty();
    }

    [Fact(DisplayName = "Pessoa com deficiência que optou pelas cotas concorre também à AC_PCD, avaliada sobre o snapshot")]
    public void PessoaComDeficienciaQueOptouPelasCotas_ConcorreTambemAAcPcd()
    {
        ModalidadesDeConcorrencia modalidades = Avaliar(Configuracao(derivaModalidade: true), Respostas(
            ondeCursou: OrigemEscolar.SomentePublica, pcd: true, ep: true, ppi: false, q: false, renda: false)).Modalidades;

        modalidades.Situacao.Should().Be(SituacaoDasModalidades.Concorre);
        modalidades.Itens.Select(static m => m.Codigo).Should().Equal("AC", "AC_PCD", "LI_EP", "LI_PCD");
    }

    [Fact(DisplayName = "Sem a opção pelas cotas, o candidato concorre só à ampla concorrência")]
    public void SemOpcaoPelasCotas_ConcorreSoAAmpla()
    {
        ModalidadesDeConcorrencia modalidades = Avaliar(Configuracao(derivaModalidade: true), Respostas(
            ondeCursou: OrigemEscolar.SomentePublica, pcd: false, ep: false, ppi: false, q: false, renda: false)).Modalidades;

        modalidades.Situacao.Should().Be(SituacaoDasModalidades.Concorre);
        modalidades.Itens.Select(static m => m.Codigo).Should().Equal("AC");
    }

    [Fact(DisplayName = "Origem escolar em branco deixa faltar resposta, e a origem escolar é o que falta, com rótulo e seção")]
    public void OrigemEscolarEmBranco_FaltaResponderAOrigem()
    {
        ModalidadesDeConcorrencia modalidades = Avaliar(Configuracao(derivaModalidade: true), Respostas(
            ondeCursou: null, pcd: false, ep: true, ppi: false, q: false, renda: false)).Modalidades;

        modalidades.Situacao.Should().Be(SituacaoDasModalidades.FaltaResponder);
        modalidades.Itens.Should().BeEmpty();
        modalidades.Pendencias.Should().Contain(new PendenciaDaAvaliacao(OrigemEscolar.DadoOndeCursou, $"Rótulo de {OrigemEscolar.DadoOndeCursou}", Secao));
        modalidades.Pendencias.Select(static p => p.DadoCodigo).Should().NotContain("CONCORRER_EP", "o que já foi respondido não falta");
    }

    [Fact(DisplayName = "Sem derivação da modalidade, a avaliação diz que não deriva, sem situação nem item")]
    public void SemDerivacao_NaoDeriva()
    {
        ModalidadesDeConcorrencia modalidades = Avaliar(Configuracao(derivaModalidade: false), Respostas(
            ondeCursou: OrigemEscolar.SomentePublica, pcd: false, ep: true, ppi: true, q: false, renda: true)).Modalidades;

        modalidades.Should().Be(ModalidadesDeConcorrencia.SemDerivacao);
    }

    [Fact(DisplayName = "As dependências da avaliação são os campos que a matriz alcança, inclusive pela origem escolar")]
    public void Dependencias_SaoOsCamposQueAMatrizAlcanca()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.Dependencias(Configuracao(derivaModalidade: true));

        dependencias.Dados.Should().BeEquivalentTo(Perguntas);
        dependencias.Grupos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem derivação da modalidade, a avaliação não depende de campo nenhum")]
    public void SemDerivacao_SemDependencias()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.Dependencias(Configuracao(derivaModalidade: false));

        dependencias.Dados.Should().BeEmpty();
        dependencias.Grupos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A resposta que decide se um campo da matriz aparece também é dependência, e é ela que falta enquanto não se responde")]
    public void CampoDaMatrizCondicionado_ARespostaQueOExibeEDependencia()
    {
        ConfiguracaoAvaliavel configuracao = Configuracao(derivaModalidade: true, rendaSoParaBaixaRenda: true);
        Dictionary<string, JsonElement> semBaixaRenda = Respostas(
            ondeCursou: OrigemEscolar.SomentePublica, pcd: false, ep: true, ppi: false, q: false, renda: true);

        AvaliacaoDaInscricao.Dependencias(configuracao).Dados.Should().Contain(BaixaRenda);
        Avaliar(configuracao, semBaixaRenda).Modalidades.Pendencias.Select(static p => p.DadoCodigo)
            .Should().Equal([BaixaRenda], "o campo de renda ainda não aparece: falta a resposta que decide se ele aparece");
    }

    [Fact(DisplayName = "O Fator depende do dado que a configuração do FADA cita, e só dele, sem a matriz de modalidades")]
    public void DependenciasDoFator_SaoODadoDeElegibilidadeCitado()
    {
        ConfiguracaoAvaliavel configuracao = Configuracao(derivaModalidade: true);

        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDoFator(configuracao, Fada("CONCORRER_EP"));

        dependencias.Dados.Should().Equal(["CONCORRER_EP"]);
        dependencias.Grupos.Should().BeEmpty();
    }

    [Fact(DisplayName = "O dado de elegibilidade derivado traz os campos de que a derivação depende")]
    public void DependenciasDoFator_DadoDerivadoTrazOsCamposDaDerivacao()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDoFator(
            Configuracao(derivaModalidade: false), Fada(OrigemEscolar.DadoEgresso));

        dependencias.Dados.Should().Contain([OrigemEscolar.DadoOndeCursou, OrigemEscolar.DadoFormaDeConclusao]);
        dependencias.Dados.Should().NotContain(OrigemEscolar.DadoEgresso, "o derivado não é perguntado");
    }

    [Fact(DisplayName = "O campo com os municípios do FADA entra nas dependências do Fator, com o campo que decide se ele aparece")]
    public void DependenciasDoFator_CampoDeMunicipioDoFadaEntraComOQueOExibe()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDoFator(
            Configuracao(derivaModalidade: false, municipioDoFada: true), Fada(dadoElegibilidade: null));

        dependencias.Dados.Should().BeEquivalentTo([ReservaDeVagasDeTeste.MunicipioDoFada, PedeOFator]);
    }

    [Fact(DisplayName = "O campo com os municípios do FADA dentro de um grupo repetível entra como GRUPO.DADO, com o grupo e o que o exibe")]
    public void DependenciasDoFator_CampoDeMunicipioNoGrupoEntraComoMembro()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDoFator(
            Configuracao(derivaModalidade: false, municipioDoFada: false, municipioNoGrupo: true), Fada(dadoElegibilidade: null));

        dependencias.Dados.Should().BeEquivalentTo([$"{GrupoDeMunicipios}.{ReservaDeVagasDeTeste.MunicipioDoFada}", PedeOFator]);
        dependencias.Grupos.Should().Equal([GrupoDeMunicipios]);
    }

    [Fact(DisplayName = "Processo sem FADA não tem Fator: as dependências são vazias")]
    public void DependenciasDoFator_SemFada_Vazias()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDoFator(
            Configuracao(derivaModalidade: true, municipioDoFada: true), fada: null);

        dependencias.Dados.Should().BeEmpty();
        dependencias.Grupos.Should().BeEmpty();
    }

    [Fact(DisplayName = "A modalidade citada por uma condição sobre a inscrição depende dos mesmos campos de que a modalidade deriva")]
    public void DependenciasDosDadosCitados_ModalidadeCitada_SaoOsCamposDaModalidade()
    {
        ConfiguracaoAvaliavel configuracao = Configuracao(derivaModalidade: true);

        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDosDadosCitados(configuracao, [AvaliacaoDaInscricao.DadoDaModalidade]);

        dependencias.Dados.Should().Equal(AvaliacaoDaInscricao.Dependencias(configuracao).Dados);
    }

    [Fact(DisplayName = "O campo citado traz a resposta que decide se ele aparece")]
    public void DependenciasDosDadosCitados_CampoComExibicao_TrazOQueOExibe()
    {
        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDosDadosCitados(
            Configuracao(derivaModalidade: false, rendaSoParaBaixaRenda: true), ["CONCORRER_RENDA"]);

        dependencias.Dados.Should().BeEquivalentTo(["CONCORRER_RENDA", BaixaRenda]);
        dependencias.Grupos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Dos dados citados, só os derivados do sistema calculados antes da avaliação são alcançados; a modalidade da 2ª opção não")]
    public void DerivadosDoSistemaAlcancados_SoOsCalculadosAntesDaAvaliacao()
    {
        IReadOnlySet<string> alcancados = AvaliacaoDaInscricao.DerivadosDoSistemaAlcancados(
            Configuracao(derivaModalidade: true), ["FAIXA_ETARIA", AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao, "CONCORRER_PCD"]);

        alcancados.Should().BeEquivalentTo(["FAIXA_ETARIA"]);
    }

    [Theory(DisplayName = "A modalidade da 2ª opção, citada ou na exibição de um campo citado, alcança os derivados de que a modalidade depende")]
    [InlineData(AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao)]
    [InlineData("CAMPO_DA_SEGUNDA_OPCAO")]
    public void DerivadosDoSistemaAlcancados_ModalidadeDaSegundaOpcao_TrazOsDerivadosDaModalidade(string citado)
    {
        DerivacaoDoDado modalidade = DerivacaoDoDado.Criar(
            AvaliacaoDaInscricao.DadoDaModalidade, [RegraDerivacao.Criar(Igual("UF_RESIDENCIA", "PA"), "AC").Value!], ["UF_RESIDENCIA"], ["AC"]).Value!;
        DefinicaoItem campo = new("CAMPO_DA_SEGUNDA_OPCAO", Igual(AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao, "AC"), Obrigatoriedade.Sempre, []);
        ConfiguracaoAvaliavel configuracao = Configuracao(derivaModalidade: false) with
        {
            Definicao = new DefinicaoFormulario([new DefinicaoPagina(Pagina, null, [campo], [])], [], [modalidade]),
        };

        AvaliacaoDaInscricao.DerivadosDoSistemaAlcancados(configuracao, [citado]).Should().BeEquivalentTo(["UF_RESIDENCIA"]);
    }

    [Fact(DisplayName = "A modalidade da segunda opção traz o grupo de que a regra da modalidade depende")]
    public void DependenciasDosDadosCitados_ModalidadeDaSegundaOpcao_TrazGrupoDoAgregado()
    {
        DefinicaoGrupo grupo = new("FAMILIA_INSCRICAO", null, Obrigatoriedade.Sempre, 0, null,
            [new DefinicaoItem("PROPRIEDADE_RURAL", null, Obrigatoriedade.Sempre, [])], incluiCandidato: false);
        DerivacaoDoDado modalidade = DerivacaoDoDado.Criar(AvaliacaoDaInscricao.DadoDaModalidade,
            [RegraDerivacao.Criar(Igual("PROPRIEDADE_NA_FAMILIA", "SIM"), "AC").Value!], ["PROPRIEDADE_NA_FAMILIA"], ["AC"]).Value!;
        ConfiguracaoAvaliavel configuracao = Configuracao(derivaModalidade: false) with
        {
            Definicao = new DefinicaoFormulario([new DefinicaoPagina(Pagina, null, [], [grupo])], [], [modalidade],
                [new DefinicaoAgregado("PROPRIEDADE_NA_FAMILIA", "FAMILIA_INSCRICAO", "PROPRIEDADE_RURAL", OperacaoAgregado.Existe)]),
        };

        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.DependenciasDosDadosCitados(configuracao, [AvaliacaoDaInscricao.DadoDaModalidadeDaSegundaOpcao]);

        dependencias.Grupos.Should().Contain("FAMILIA_INSCRICAO");
        dependencias.Dados.Should().Contain("FAMILIA_INSCRICAO.PROPRIEDADE_RURAL");
    }

    private static PredicadoDnf Igual(string dado, string valor) =>
        PredicadoDnf.CriarDeCondicoesAgrupadas([(0, CondicaoDnf.Criar(dado, Operador.Igual, JsonSerializer.SerializeToElement(valor)).Value!)]).Value!;

    private static ResultadoDaAvaliacaoDaInscricao Avaliar(ConfiguracaoAvaliavel configuracao, Dictionary<string, JsonElement> respostas)
    {
        Kernel.Results.Result<ResultadoDaAvaliacaoDaInscricao> resultado = AvaliacaoDaInscricao.Avaliar(
            configuracao,
            new EntradaDaAvaliacaoDaInscricao(
                respostas,
                new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>(StringComparer.Ordinal),
                new Dictionary<string, DadoResolvido>(StringComparer.Ordinal),
                new HashSet<string>(StringComparer.Ordinal),
                Envio: null, Apresentacoes: EntradaDaAvaliacaoDaInscricao.SemApresentacoes));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    private static ConfiguracaoDoFada Fada(string? dadoElegibilidade) =>
        ConfiguracaoDoFada.Criar(ReferenciaRegra.De(RegraDoFada.Multiplicativo.Codigo(), "v1", new string('e', 64)), 1.20m, null, dadoElegibilidade, new BaseLegalCongelada(Guid.CreateVersion7(), "PORTARIA_UNIFESSPA_NO_2514_2023", "PORTARIA", "Portaria de teste", "Inclusão regional", [("1504208", "Marabá", "PA")])).Value!;
}
