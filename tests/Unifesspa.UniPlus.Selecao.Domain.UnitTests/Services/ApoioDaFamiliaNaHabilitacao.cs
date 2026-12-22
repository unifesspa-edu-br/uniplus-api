namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ApoioDaAvaliacaoDosDocumentos;

/// <summary>Uma pessoa da composição familiar informada, com o vínculo e a data de nascimento.</summary>
internal sealed record PessoaDaFamilia(string Id, string Parentesco, string Nascimento);

/// <summary>
/// O processo com os formulários da inscrição e da habilitação em que a família informada na habilitação decide os documentos
/// pedidos, com as condições e os grupos de comprovação do edital do PSR 2027. Pessoas fictícias.
/// </summary>
internal static class ApoioDaFamiliaNaHabilitacao
{
    internal const string Grupo = "GRUPO_COMPOSICAO_FAMILIAR";
    internal const string Pergunta = "PERGUNTA_DA_INSCRICAO";
    internal const string Parentesco = "PARENTESCO_MEMBRO_FAMILIA";
    private static readonly string[] VagasDeBaixaRenda = ["LB_EP", "LB_PCD", "LB_PPI", "LB_Q"];
    private static readonly string[] MenoresSobResponsabilidade = ["FILHO", "ENTEADO", "MENOR_SOB_GUARDA"];
    private static readonly string[] CandidatoEMenoresSobResponsabilidade = ["PROPRIO_CANDIDATO", .. MenoresSobResponsabilidade];

    internal static readonly PessoaDaFamilia Candidata = new("candidata", "PROPRIO_CANDIDATO", "2000-10-10");
    internal static readonly PessoaDaFamilia Mae = new("mae", "PAI_OU_MAE", "1975-05-12");
    internal static readonly PessoaDaFamilia Filho = new("filho", "FILHO", "2020-03-03");
    internal static readonly PessoaDaFamilia Irmao = new("irmao", "IRMAO", "2014-08-20");

    /// <summary>A configuração avaliável e o nome de cada exigência, para o teste dizer o que se pede a cada pessoa.</summary>
    internal sealed record Cenario(ConfiguracaoAvaliavel Configuracao, IReadOnlyDictionary<Guid, string> Nomes);

    internal static Cenario Montar()
    {
        FormularioProcesso inscricao = Formulario(PapelDoFormularioDeTeste.Inscricao, FaseDaInscricao);
        FormularioProcesso habilitacao = Formulario(PapelDoFormularioDeTeste.Habilitacao, FaseDaHabilitacao);
        ExigenciasDaFamilia exigencias = ExigenciasDaFamilia.Novas();
        ConfiguracaoAvaliavel configuracao = new(
            DefinicaoDosDoisFormularios(),
            new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal),
            RegrasDeComprovacaoDaVersao.DaConfiguracaoPublicada(exigencias.Regras()),
            [Campo(Pergunta).Em(inscricao)], [GrupoColetadoDaFamilia().Em(habilitacao)], [],
            [FaseDaInscricao, FaseDaHabilitacao], [inscricao, habilitacao])
        {
            FormulariosDeRecurso = new HashSet<CodigoDoFormulario>(),
            FormulariosAvaliados = [habilitacao],
        };

        return new Cenario(configuracao, exigencias.Nomes());
    }

    internal static ResultadoDaAvaliacaoDaInscricao Avaliar(ConfiguracaoAvaliavel configuracao, string modalidade, params PessoaDaFamilia[] familia)
    {
        Kernel.Results.Result<ResultadoDaAvaliacaoDaInscricao> resultado = AvaliacaoDaInscricao.Avaliar(configuracao, Entrada(modalidade, familia));
        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        return resultado.Value!;
    }

    /// <summary>Cada documento obrigatório que falta: as alternativas, por nome, e a pessoa a quem se pede.</summary>
    internal static IEnumerable<(string Documentos, string? Pessoa)> Faltas(Cenario cenario, ResultadoDaAvaliacaoDaInscricao resultado) =>
        resultado.Documentos.Ausentes.Select(falta =>
            (string.Join(" | ", falta.Alternativas.Select(d => cenario.Nomes[d.Id]).Order(StringComparer.Ordinal)), falta.OcorrenciaId));

    private static EntradaDaAvaliacaoDaInscricao Entrada(string modalidade, PessoaDaFamilia[] familia) =>
        new(
            new Dictionary<string, JsonElement>(StringComparer.Ordinal),
            new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>(StringComparer.Ordinal) { [Grupo] = [.. familia.Select(Ocorrencia)] },
            DadosDaInscricaoEDaConvocacao(modalidade),
            new HashSet<string>(StringComparer.Ordinal),
            Envio: null, Apresentacoes: EntradaDaAvaliacaoDaInscricao.SemApresentacoes)
        {
            Referencias = new Dictionary<string, DateOnly>(StringComparer.Ordinal) { [IdadeDoMembro.Maioridade] = new DateOnly(2027, 1, 29) },
        };

    private static Dictionary<string, DadoResolvido> DadosDaInscricaoEDaConvocacao(string modalidade) =>
        new(StringComparer.Ordinal)
        {
            [ModalidadeDaConvocacao] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(modalidade)),
            ["DOCUMENTO_IDENTIFICACAO"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("RG")),
            ["NACIONALIDADE"] = DadoResolvido.Resolvido(JsonSerializer.SerializeToElement("BRASILEIRO_NATO")),
        };

    private static OcorrenciaRespondida Ocorrencia(PessoaDaFamilia pessoa) =>
        new(pessoa.Id, new Dictionary<string, JsonElement>(StringComparer.Ordinal)
        {
            [Parentesco] = JsonSerializer.SerializeToElement(pessoa.Parentesco),
            [IdadeDoMembro.Nascimento] = JsonSerializer.SerializeToElement(pessoa.Nascimento),
        });

    private static DefinicaoFormulario DefinicaoDosDoisFormularios() =>
        new(
            [
                Pagina(PapelDoFormularioDeTeste.Inscricao, [new DefinicaoItem(Pergunta, null, Obrigatoriedade.Sempre, [])], []),
                Pagina(PapelDoFormularioDeTeste.Habilitacao, [], [DefinicaoDoGrupo()]),
            ],
            [],
            []);

    private static DefinicaoPagina Pagina(PapelDoFormularioDeTeste papel, IReadOnlyList<DefinicaoItem> itens, IReadOnlyList<DefinicaoGrupo> grupos) =>
        new(DefinicaoDoProcesso.CodigoDaPagina(FormularioDeTeste.CodigoDoPapel(papel), Secao), null, itens, grupos);

    private static DefinicaoGrupo DefinicaoDoGrupo() => new(
        Grupo, SoNasVagasDeBaixaRenda(), Obrigatoriedade.Sempre, 1, null,
        [new DefinicaoItem(IdadeDoMembro.Nascimento, null, Obrigatoriedade.Sempre, []), new DefinicaoItem(Parentesco, null, Obrigatoriedade.Sempre, [])],
        incluiCandidato: true);

    private static PredicadoDnf SoNasVagasDeBaixaRenda() => PredicadoDnf.CriarDeCondicoesAgrupadas(
        [(1, CondicaoDnf.Criar(ModalidadeDaConvocacao, Operador.AlgumDe, JsonSerializer.SerializeToElement(VagasDeBaixaRenda)).Value!)]).Value!;

    private static GrupoColetado GrupoColetadoDaFamilia() =>
        GrupoColetadoDeTeste.Agrupando(Grupo, 1)
            .NaSecao(Secao)
            .ComRotulo("Pessoas da composição familiar")
            .ComOcorrencias(1, null)
            .IncluindoOCandidato()
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .ComCampos(Campo(IdadeDoMembro.Nascimento, etapa: null), Campo(Parentesco, etapa: null))
            .Construir();

    private sealed record ExigenciasDaFamilia(
        DocumentoExigido Identidade, DocumentoExigido Cpf,
        DocumentoExigido RgDeMembro, DocumentoExigido CinDeMembro, DocumentoExigido CpfDeMembro,
        DocumentosDoMenor Menor)
    {
        internal static ExigenciasDaFamilia Novas() => new(
            Exigencia("RG", DocumentoDeIdentificacaoRg()),
            Exigencia("CPF", DocumentoDeIdentificacaoRg()),
            Exigencia("RG", MembroComDocumentoProprio()),
            Exigencia("CIN", MembroComDocumentoProprio()),
            Exigencia("CPF", MembroComDocumentoProprio()),
            DocumentosDoMenor.Novos());

        internal List<RegraDeComprovacao> Regras() =>
        [
            RegraDeComprovacao.CriarRegraDeDocumento(Identidade, 0).Value!,
            RegraDeComprovacao.CriarRegraDeDocumento(Cpf, 1).Value!,
            UmDosDois(2, RgDeMembro, CinDeMembro),
            RegraDeComprovacao.CriarRegraDeDocumento(CpfDeMembro, 3, grupoDoFormularioParaRepeticao: Grupo).Value!,
            Menor.Regra(4),
        ];

        internal Dictionary<Guid, string> Nomes() => new()
        {
            [Identidade.Id] = "rg",
            [Cpf.Id] = "cpf",
            [RgDeMembro.Id] = "rg do membro",
            [CinDeMembro.Id] = "cin do membro",
            [CpfDeMembro.Id] = "cpf do membro",
            [Menor.Certidao.Id] = "certidão do menor",
            [Menor.Cin.Id] = "cin do menor",
            [Menor.Rg.Id] = "rg do menor",
            [Menor.Cpf.Id] = "cpf do menor",
        };

        private static RegraDeComprovacao UmDosDois(int ordem, DocumentoExigido primeiro, DocumentoExigido segundo) =>
            RegraDeComprovacao.CriarGrupo(
                new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), ordem, [],
                [RegraDeComprovacao.CriarRegraDeDocumento(primeiro, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(segundo, 1).Value!],
                grupoDoFormularioParaRepeticao: Grupo).Value!;
    }

    /// <summary>Do menor sob responsabilidade do candidato: a certidão de nascimento, ou o documento de identidade com o CPF.</summary>
    private sealed record DocumentosDoMenor(DocumentoExigido Certidao, DocumentoExigido Cin, DocumentoExigido Rg, DocumentoExigido Cpf)
    {
        internal static DocumentosDoMenor Novos() => new(
            Exigencia("CERTIDAO_NASCIMENTO", MenorSobResponsabilidade()),
            Exigencia("CIN", MenorSobResponsabilidade()),
            Exigencia("RG", MenorSobResponsabilidade()),
            Exigencia("CPF", MenorSobResponsabilidade()));

        internal RegraDeComprovacao Regra(int ordem) =>
            RegraDeComprovacao.CriarGrupo(
                new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), ordem, [],
                [RegraDeComprovacao.CriarRegraDeDocumento(Certidao, 0).Value!, IdentidadeComCpf(1)],
                grupoDoFormularioParaRepeticao: Grupo).Value!;

        private RegraDeComprovacao IdentidadeComCpf(int ordem) =>
            RegraDeComprovacao.CriarGrupo(
                new(FormaDeComprovacao.TodosOsItens, null, null), ordem, [],
                [IdentidadeDoMenor(), RegraDeComprovacao.CriarRegraDeDocumento(Cpf, 1).Value!]).Value!;

        private RegraDeComprovacao IdentidadeDoMenor() =>
            RegraDeComprovacao.CriarGrupo(
                new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [],
                [RegraDeComprovacao.CriarRegraDeDocumento(Cin, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(Rg, 1).Value!]).Value!;
    }

    private static CondicaoGatilho[] DocumentoDeIdentificacaoRg() => [Condicao(0, "DOCUMENTO_IDENTIFICACAO", Operador.Igual, "RG")];

    // Pessoa da família que não é a candidata nem o menor que já tem exigência própria.
    private static CondicaoGatilho[] MembroComDocumentoProprio() =>
    [
        Condicao(0, ModalidadeDaConvocacao, Operador.AlgumDe, VagasDeBaixaRenda),
        Condicao(0, IdadeDoMembro.Maioridade, Operador.Igual, true),
        Condicao(0, Parentesco, Operador.Diferente, "PROPRIO_CANDIDATO"),
        Condicao(1, ModalidadeDaConvocacao, Operador.AlgumDe, VagasDeBaixaRenda),
        Condicao(1, IdadeDoMembro.Maioridade, Operador.Igual, false),
        Condicao(1, Parentesco, Operador.NenhumDe, CandidatoEMenoresSobResponsabilidade),
    ];

    private static CondicaoGatilho[] MenorSobResponsabilidade() =>
    [
        Condicao(0, ModalidadeDaConvocacao, Operador.AlgumDe, VagasDeBaixaRenda),
        Condicao(0, Parentesco, Operador.AlgumDe, MenoresSobResponsabilidade),
        Condicao(0, IdadeDoMembro.Maioridade, Operador.Igual, false),
    ];

    private static CondicaoGatilho Condicao<TValor>(int clausula, string dado, Operador operador, TValor valor) =>
        CondicaoGatilho.Criar(clausula, dado, operador, JsonSerializer.SerializeToElement(valor)).Value!;

    private static DocumentoExigido Exigencia(string tipo, CondicaoGatilho[] condicoes) =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), tipo, tipo, "CAT", ProtecaoDoDocumentoDeTeste.Pessoal))
            .NaFase(FaseDaHabilitacao.Id, PapelDoFormularioDeTeste.Habilitacao)
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Condicional, condicoes))
            .ComIndeferimento(new IndeferimentoDoDocumento(true, null, []))
            .ComRequisitos(new RequisitosDoDocumento(Qualquer, null, null, null))
            .ComDados(null)
            .Criar().Value!;
}
