namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ProcessoComHabilitacaoDeTeste;

/// <summary>
/// O processo com habilitação em que a família informada decide os documentos, com as condições do edital do PSR 2027: a
/// candidata entrega os próprios RG e CPF uma vez; o menor sob responsabilidade dela, a certidão ou a identidade com o CPF; e
/// os demais membros, a identidade (RG ou CIN) e o CPF. O nascimento de cada um vai até o dia do envio.
/// </summary>
internal static class ProcessoComFamiliaNaHabilitacaoDeTeste
{
    internal const string Parentesco = CandidatoComoMembro.DadoParentesco;
    internal const string CpfDoMembroDaFamilia = "CPF_MEMBRO_FAMILIA";
    internal const string Nome = "NOME_MEMBRO_FAMILIA";

    private static readonly string[] MenoresSobResponsabilidade = ["FILHO", "ENTEADO", "MENOR_SOB_GUARDA"];

    /// <summary>Os dados calculados que o cenário congela, com a maioridade de quem é da família.</summary>
    internal static IReadOnlyDictionary<string, DadoDerivadoCongelado> DadosCalculadosComAMaioridade { get; } =
        new Dictionary<string, DadoDerivadoCongelado>(DadosCalculadosComAModalidadeDaConvocacao, StringComparer.Ordinal)
        {
            [IdadeDoMembro.Maioridade] = DadosDerivadosCongeladosDeTeste.Padrao["FAIXA_ETARIA"] with
            {
                Codigo = IdadeDoMembro.Maioridade,
                Nome = "Maior de idade",
                Dominio = TipoDoDado.SimOuNao,
            },
        };

    internal static ProcessoSeletivo Montar(string nome, bool perguntaOCpfDosMembros = false, string classificacaoDoNome = "PESSOAL") =>
        MontarCom(nome, Familia(perguntaOCpfDosMembros, classificacaoDoNome), static fase =>
        [
            Documento(fase, "RG", 0), Documento(fase, "CPF", 1),
            IdentidadeDoMembro(fase, 2), CpfDoMembro(fase, 3), DocumentosDoMenor(fase, 4),
        ]);

    /// <summary>
    /// Pede dois itens entre o comprovante de residência e a identidade ou a CNH de cada pessoa da família que não é a candidata.
    /// </summary>
    internal static ProcessoSeletivo MontarComMinimoDeDoisDocumentos(string nome) =>
        MontarCom(nome, Familia(perguntaOCpfDosMembros: false, "PESSOAL"), static fase =>
        [
            RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), 0, [],
            [
                Documento(fase, "COMPROVANTE_DE_RESIDENCIA", 0),
                AoMenosUm(1, repete: true, Documento(fase, "RG_DO_MEMBRO", 0, OutraPessoa()), Documento(fase, "CNH_DO_MEMBRO", 1, OutraPessoa())),
            ]).Value!,
        ]);

    private static ProcessoSeletivo MontarCom(string nome, GrupoColetado familia, Func<Guid, RegraDeComprovacao[]> exigencias)
    {
        ProcessoSeletivo processo = Novo(nome);
        ProcessosDeInscricaoDeTeste.RetirarComposicaoFamiliar(processo);
        Guid fase = AcrescentarHabilitacao(processo, ordem: 2);
        processo.DefinirReferenciaTemporalDados(ReferenciaTemporalDados.Criar(ReferenciaTipo.FimInscricao, null, null).Value!).IsSuccess.Should().BeTrue();
        DefinirFormularioDaHabilitacao(processo, fase, familia);
        processo.DefinirDocumentosExigidos(exigencias(fase)).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static CondicaoGatilho[] OutraPessoa() => [Condicao(Parentesco, Operador.Diferente, CandidatoComoMembro.ProprioCandidato)];

    private static GrupoColetado Familia(bool perguntaOCpfDosMembros, string classificacaoDoNome) => GrupoColetadoDeTeste.Agrupando(GrupoDaFamilia, 0)
        .ComOcorrencias(1, 10)
        .IncluindoOCandidato()
        .ComObrigatoriedade(Obrigatoriedade.Sempre)
        .ExibidoQuando(ExibicaoDeTeste.Quando(DadoDaModalidadeDaConvocacao, Operador.AlgumDe, BaixaRenda))
        .ComCampos(CamposDaFamilia(perguntaOCpfDosMembros, classificacaoDoNome))
        .Construir();

    private static DadoColetado[] CamposDaFamilia(bool perguntaOCpfDosMembros, string classificacaoDoNome)
    {
        DadoColetado nascimento = Campo(DadoColetadoDeTeste.Coletando(IdadeDoMembro.Nascimento, 0).ComRotulo("Data de nascimento")
            .DoTipo(TipoDeCampo.Data).ComRestricoes(new FaixaDeData(minima: null, LimiteDeData.NoEnvio(anos: 0, dias: 0))));
        DadoColetado parentesco = Campo(DadoColetadoDeTeste.Coletando(Parentesco, 1).ComRotulo("Parentesco").DeTexto("LIVRE"));
        DadoColetado nome = DadoColetadoDeTeste.Coletando(Nome, 2).ComRotulo("Nome").DeTexto("LIVRE")
            .ComObrigatoriedade(Obrigatoriedade.Nunca).ComClassificacao(classificacaoDoNome).Construir();
        return perguntaOCpfDosMembros
            ? [nascimento, parentesco, nome, Campo(DadoColetadoDeTeste.Coletando(CpfDoMembroDaFamilia, 3).ComRotulo("CPF").DeTexto("CPF"))]
            : [nascimento, parentesco, nome];
    }

    private static DadoColetado Campo(DadoColetadoDeTeste campo) =>
        campo.ComObrigatoriedade(Obrigatoriedade.Sempre).ComClassificacao("PESSOAL").Construir();

    private static RegraDeComprovacao IdentidadeDoMembro(Guid fase, int ordem) => AoMenosUm(ordem, repete: true,
        Documento(fase, "RG_DO_MEMBRO", 0, MembroComDocumentoProprio()), Documento(fase, "CIN_DO_MEMBRO", 1, MembroComDocumentoProprio()));

    private static RegraDeComprovacao CpfDoMembro(Guid fase, int ordem) => RegraDeComprovacao.CriarRegraDeDocumento(
        Exigencia(fase, "CPF_DO_MEMBRO", MembroComDocumentoProprio()), ordem, grupoDoFormularioParaRepeticao: GrupoDaFamilia).Value!;

    private static RegraDeComprovacao DocumentosDoMenor(Guid fase, int ordem) => AoMenosUm(ordem, repete: true,
        Documento(fase, "CERTIDAO_DO_MENOR", 0, MenorSobResponsabilidade()),
        RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.TodosOsItens, null, null), 1, [],
        [
            AoMenosUm(0, repete: false, Documento(fase, "CIN_DO_MENOR", 0, MenorSobResponsabilidade()), Documento(fase, "RG_DO_MENOR", 1, MenorSobResponsabilidade())),
            Documento(fase, "CPF_DO_MENOR", 1, MenorSobResponsabilidade()),
        ]).Value!);

    private static RegraDeComprovacao AoMenosUm(int ordem, bool repete, params RegraDeComprovacao[] itens) => RegraDeComprovacao.CriarGrupo(
        new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), ordem, [], itens, repete ? GrupoDaFamilia : null).Value!;

    private static RegraDeComprovacao Documento(Guid fase, string tipo, int ordem, params CondicaoGatilho[] condicoes) =>
        RegraDeComprovacao.CriarRegraDeDocumento(Exigencia(fase, tipo, condicoes), ordem).Value!;

    // Quem não é a candidata nem o menor que tem pedido próprio.
    private static CondicaoGatilho[] MembroComDocumentoProprio() =>
    [
        Condicao(DadoDaModalidadeDaConvocacao, Operador.AlgumDe, BaixaRenda),
        Condicao(IdadeDoMembro.Maioridade, Operador.Igual, true),
        Condicao(Parentesco, Operador.Diferente, CandidatoComoMembro.ProprioCandidato),
        Condicao(DadoDaModalidadeDaConvocacao, Operador.AlgumDe, BaixaRenda, clausula: 1),
        Condicao(IdadeDoMembro.Maioridade, Operador.Igual, false, clausula: 1),
        Condicao(Parentesco, Operador.NenhumDe, (string[])[CandidatoComoMembro.ProprioCandidato, .. MenoresSobResponsabilidade], clausula: 1),
    ];

    private static CondicaoGatilho[] MenorSobResponsabilidade() =>
    [
        Condicao(DadoDaModalidadeDaConvocacao, Operador.AlgumDe, BaixaRenda),
        Condicao(Parentesco, Operador.AlgumDe, MenoresSobResponsabilidade),
        Condicao(IdadeDoMembro.Maioridade, Operador.Igual, false),
    ];
}
