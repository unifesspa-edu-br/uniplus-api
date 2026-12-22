namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Retificacao;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Seed;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>Cadastros que têm todo código citado por um documento de teste, para que a leitura dele não recuse nenhuma parte.</summary>
internal static class CadastrosDoDocumentoDeTeste
{
    private static readonly string[] Opcoes = ["O1", "O2", "O3"];
    private static readonly string[] MotivosDesfavoraveis = ["MOTIVO_NEGATIVO", "INSCRICAO_INCOMPLETA", "NOTA_ABAIXO_DO_MINIMO"];

    public static CadastrosCitadosNoDocumento Para(DeclaracoesDoDocumento declaracoes)
    {
        CodigosCitadosPorCadastro codigos = CodigosCitadosNoDocumento.Em(declaracoes);
        return new(DateTimeOffset.UnixEpoch, codigos.Motivos.ToDictionary(static motivo => (motivo.TipoDeDecisao, motivo.Codigo), Motivo))
        {
            Unidades = Cada(codigos.Unidades, Unidade),
            TiposDeProcesso = Cada(SeCitado(codigos.TipoDeProcesso), static codigo => TipoProcessoSnapshot.Criar(CadastrosVivos.IdentidadeDe(codigo), codigo, "Processo de teste").Value!),
            TiposFase = Cada(codigos.TiposFase, TipoDeFase),
            TiposDeBanca = Cada(codigos.TiposDeBanca, static codigo => TiposDeBancaCopiadosDeTeste.De(CatalogoDe<TipoDeBanca>.Obter(codigo), CadastrosVivos.IdentidadeDe(codigo))),
            TiposDeEtapa = Cada(codigos.TiposDeEtapa, TipoDeEtapa),
            CategoriasDeDocumento = Cada(codigos.CategoriasDeDocumento, static codigo => new CategoriaDeDocumentoCitada(CadastrosVivos.IdentidadeDe(codigo), codigo, codigo)),
            Localidades = Cada(SeCitado(codigos.Localidade), static codigo => LocalidadeRegente.Criar(codigo, "Marabá", "PA").Value!),
            QuadrosDePesos = Cada(SeCitado(codigos.ResolucaoDePesos), static _ => new QuadroDePesosCitado(QuadroPesoAreaEnemDeTeste.Completo(), [])),
            VagasEExigencias = VagasEExigencias(codigos),
            Catalogo = Catalogo(codigos),
        };
    }

    private static UnidadeCitada Unidade(string codigo) =>
        new(CadastrosVivos.IdentidadeDe(codigo), UnidadeAdministradoraSnapshot.Criar(codigo, codigo, "ceps", "Unidade de teste", "ADMINISTRATIVA").Value!);

    private static TipoEtapaSnapshot TipoDeEtapa(string codigo) =>
        TipoEtapaSnapshot.Criar(CadastrosVivos.IdentidadeDe(codigo), codigo, "Etapa de teste",
            admitePontuacao: true, admiteEliminacao: true, notaDeOrigemNoEnem: codigo.Contains("ENEM", StringComparison.Ordinal), exigeCorrecaoIndependente: false).Value!;

    private static CadastrosDasVagasEDasExigenciasCitados VagasEExigencias(CodigosCitadosPorCadastro codigos) => new()
    {
        OfertasDeCurso = Cada(codigos.OfertasDeCurso, OfertaDeCurso),
        Modalidades = Cada(codigos.Modalidades, Modalidade),
        ReferenciasDemograficas = Cada(codigos.ReferenciasDemograficas, static codigo =>
            ReferenciaReservaDemograficaSnapshot.Criar(CadastrosVivos.IdentidadeDe(codigo), codigo, 70m, 2m, 8m, "Censo de teste").Value!),
        CondicoesDeAtendimento = Cada(codigos.CondicoesDeAtendimento, OpcaoDeAtendimento),
        RecursosDeAcessibilidade = Cada(codigos.RecursosDeAcessibilidade, OpcaoDeAtendimento),
        TiposDeDeficiencia = Cada(codigos.TiposDeDeficiencia, OpcaoDeAtendimento),
        TiposDeDocumento = Cada(codigos.TiposDeDocumento, TipoDeDocumento),
        BasesLegaisDoFada = Cada(SeCitado(codigos.BaseLegalDoFada), static codigo =>
            new BaseLegalCongelada(Guid.CreateVersion7(), codigo, "RESOLUCAO", "Resolução de teste", "Descrição de teste", [("1504208", "Marabá", "PA")])),
    };

    private static OfertaDeCursoCitada OfertaDeCurso(string codigo) => new(
        CadastrosVivos.IdentidadeDe(codigo), codigo, "Curso de teste", "Bacharelado", "Campus de Marabá", "Marabá", "REGULAR", ["NOTURNO"], null, "HUMANISTICA_I", "Humanística I");

    private static CopiaDoTipoDeDocumento TipoDeDocumento(string codigo) =>
        new(CadastrosVivos.IdentidadeDe(codigo), codigo, "Documento de teste", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal) { PadraoDeArquivo = new(["PDF"], 2000) };

    private static CadastrosDoCatalogoCitados Catalogo(CodigosCitadosPorCadastro codigos) => new()
    {
        Regras = RegraCatalogoSeed.Itens.Where(item => codigos.Regras.Contains((item.Codigo, item.Versao)))
            .ToDictionary(static item => (item.Codigo, item.Versao), static item => RegraDoCatalogoCitada.De(item.ParaRegraDoCatalogo())),
        DadosDoCandidato = Cada(codigos.DadosDoCandidato, Dado),
        DadosDoDesempate = Cada(codigos.DadosDoCandidato, static codigo => DescritorDadoCandidato.Criar(codigo, TipoDominioDado.CategoricoEstatico, Opcoes).Value!),
        DadosParaOpcoes = Cada(codigos.DadosDoCandidato, static codigo => new DadoDoCatalogoParaOpcoes(EhOpcao(codigo), AdmiteVarios(codigo), [], codigo)),
        VersoesDeTermo = codigos.VersoesDeTermo.ToDictionary(static versao => versao, static versao => new VersaoTermoEscolhida(
            CadastrosVivos.IdentidadeDe(versao.Codigo), Guid.CreateVersion7(), versao.Codigo, versao.Numero, new("Termo de teste", "Texto do termo.", "Lei nº 9.784/1999", new string('a', 64)))),
        TiposDeAto = codigos.TiposDeAto.ToHashSet(StringComparer.Ordinal),
    };

    private static string[] SeCitado(string? codigo) => codigo is null ? [] : [codigo];

    private static Dictionary<string, T> Cada<T>(IReadOnlyList<string> codigos, Func<string, T> criar) => codigos.ToDictionary(static codigo => codigo, criar, StringComparer.Ordinal);

    private static OrigemDoTipoDeFase TipoDeFase(string codigo) => OrigensDoTipoDeFaseDeTeste.Da(
        CadastrosVivos.IdentidadeDe(codigo), codigo, OrigemDataFase.NoEdital, agrupaEtapas: codigo == "AVALIACAO", permitePedidoDeReenvio: false,
        coletaInscricao: codigo == "INSCRICAO", coletaSolicitacaoIsencao: false);

    private static ModalidadeNoCadastro Modalidade(string codigo) => (codigo switch
    {
        "AC" => ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas),
        "AC_PCD" => ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.AcaoAfirmativa, ComposicaoVagasModalidade.RetiradaDeOutraModalidade) with
        {
            ComposicaoOrigemCodigo = "AC",
            RegraRemanejamento = RegraRemanejamentoModalidade.DestinoUnico,
            RemanejamentoDestino = "AC",
        },
        _ => ModalidadesNoCadastroDeTeste.Da(codigo, NaturezaLegalModalidade.CotaReservada, ComposicaoVagasModalidade.DentroDaReservaLegal),
    }) with
    {
        Id = CadastrosVivos.IdentidadeDe(codigo),
    };

    private static OpcaoDeAtendimentoCitada OpcaoDeAtendimento(string codigo) => new(CadastrosVivos.IdentidadeDe(codigo), codigo, codigo);

    private static MotivoDoCatalogoCitado Motivo((string Codigo, string TipoDeDecisao) motivo) => new(
        CadastrosVivos.IdentidadeDe(motivo.Codigo), CatalogoDe<TipoMotivoDeDecisao>.Obter(motivo.TipoDeDecisao), motivo.Codigo, "Motivo de teste", null,
        MotivosDesfavoraveis.Contains(motivo.Codigo) ? SentidoDoMotivo.Desfavoravel : SentidoDoMotivo.Favoravel, Ativo: true);

    private static DadoDoCandidatoCitado Dado(string codigo)
    {
        OrigemDado origem = EhCalculado(codigo) ? OrigemDado.Calculado : OrigemDado.Declarado;
        TipoDoDado tipo = TipoDe(codigo);
        FonteValoresDado? fonte = EhOpcao(codigo) ? FonteValoresDado.OpcoesDoProcesso : null;
        return new(
            new DadoDoCatalogo(
                codigo, codigo, tipo, AdmiteVarios(codigo) ? QuantidadeDeValores.VariosValores : QuantidadeDeValores.ValorUnico, origem,
                origem == OrigemDado.Calculado ? $"REGRA_DE_CALCULO:{codigo}" : $"CAMPO_FORMULARIO:{codigo}", fonte,
                codigo.Contains("MEMBRO", StringComparison.Ordinal) ? EscopoDado.MembroGrupo : EscopoDado.Candidato, true,
                ValoresDoCatalogo(codigo), false),
            ProtecaoDoDadoDeTeste.Copia(origemValores: fonte is null ? OrigemValoresColeta.Catalogo : OrigemValoresColeta.OpcoesDoProcesso, formato: tipo == TipoDoDado.Texto ? "TEXTO" : null));
    }

    private static ValorDoCatalogo[] ValoresDoCatalogo(string codigo) => [.. (codigo switch
    {
        "PARENTESCO_MEMBRO_FAMILIA" => new[] { "CANDIDATO", "OUTRO" },
        "FAIXA_DE_RENDA" => ["ATE_UM_SALARIO", "ACIMA_DE_UM_SALARIO"],
        _ when EhCalculado(codigo) => ["C1", "C2"],
        _ => [],
    }).Select(static valor => new ValorDoCatalogo(valor, valor, true))];

    private static bool EhCalculado(string codigo) => codigo == "FAIXA_DE_RENDA" || codigo.StartsWith("CALCULO", StringComparison.Ordinal);

    private static bool AdmiteVarios(string codigo) => codigo is "OPCOES_B" or "EDICOES_DO_ENEM";

    private static bool EhOpcao(string codigo) => codigo is "EDICOES_DO_ENEM" or "MODALIDADE" || codigo.Contains("OPC", StringComparison.Ordinal);

    private static TipoDoDado TipoDe(string codigo) => codigo switch
    {
        _ when EhOpcao(codigo) || codigo.StartsWith("PARENTESCO", StringComparison.Ordinal) || EhCalculado(codigo) => TipoDoDado.Opcao,
        "RENDA_PER_CAPITA" => TipoDoDado.Numerico,
        "SOLICITA_ISENCAO" => TipoDoDado.SimOuNao,
        _ when codigo.Contains("NUMERO", StringComparison.Ordinal) => TipoDoDado.Numerico,
        _ when codigo.Contains("SIM", StringComparison.Ordinal) => TipoDoDado.SimOuNao,
        _ when codigo.StartsWith("DATA", StringComparison.Ordinal) => TipoDoDado.Data,
        _ => TipoDoDado.Texto,
    };
}
