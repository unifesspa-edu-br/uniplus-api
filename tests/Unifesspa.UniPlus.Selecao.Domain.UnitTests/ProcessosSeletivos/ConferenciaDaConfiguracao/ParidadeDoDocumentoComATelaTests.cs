namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ImportacaoDoResultado;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// O documento que sai de um processo montado pela tela e a própria tela dão o mesmo resultado: as mesmas causas, na mesma ordem,
/// e o mesmo painel de conformidade. O processo é montado pelos métodos do agregado, o documento sai dele pela exportação da
/// versão publicada, e a leitura do documento recebe os cadastros que o próprio processo copiou.
/// </summary>
public sealed class ParidadeDoDocumentoComATelaTests
{
    private const int NumeroDaVersao = 1;
    private const int LimiteDeMunicipios = 100;

    public static TheoryData<string> Cenarios =>
    [
        "conforme", "sem etapas", "sem taxa declarada", "motivo desativado depois de escolhido", "prova presencial sem município", "importação por completar",
    ];

    [Theory(DisplayName = "As causas do documento são as da tela, com o mesmo código, o mesmo campo e a mesma mensagem, na mesma ordem")]
    [MemberData(nameof(Cenarios))]
    public void Causas_DoDocumentoEDaTela_SaoAsMesmasNaMesmaOrdem(string cenario)
    {
        ProcessoDeParidade processo = Montar(cenario);

        CausasDoDocumento(processo, static documento => documento).Should().Equal(CausasDaTela(processo));
    }

    [Theory(DisplayName = "O cenário só é recusado quando tem defeito: o conforme não tem causa e os demais têm")]
    [MemberData(nameof(Cenarios))]
    public void Causas_DaTela_SoExistemNoCenarioComDefeito(string cenario)
    {
        CausaDoCampo[] causas = CausasDaTela(Montar(cenario));

        (causas.Length > 0).Should().Be(cenario != "conforme");
    }

    [Theory(DisplayName = "O painel de conformidade do documento mostra os mesmos itens da tela")]
    [MemberData(nameof(Cenarios))]
    public void Painel_DoDocumentoEDaTela_MostraOsMesmosItens(string cenario)
    {
        ProcessoDeParidade processo = Montar(cenario);
        ConfiguracaoLida lida = Ler(processo, static documento => documento);

        ChecklistDeConformidade.AvaliarConformidade(lida.Configuracao, CadastrosDoDocumento(processo, lida))
            .Should().Equal(ChecklistDeConformidade.AvaliarConformidade(processo.Processo.Declaracao(), CadastrosDaTela(processo)));
    }

    [Fact(DisplayName = "O motivo desativado aponta a posição em que o documento o trouxe, e a tela a posição da exportação")]
    public void MotivoDesativado_ComAListaReordenadaNoDocumento_ApontaAPosicaoEnviada()
    {
        ProcessoDeParidade processo = ComDoisMotivosOSegundoDesativado();

        CausaDoCampo[] daTela = CausasDaTela(processo);
        CausaDoCampo[] doDocumento = CausasDoDocumento(processo, InvertendoOsMotivos);

        daTela.Should().ContainSingle().Which.Campo.Should().Be("/motivosDeDecisao/1");
        doDocumento.Should().ContainSingle().Which.Campo.Should().Be("/motivosDeDecisao/0");
        doDocumento.Select(static causa => (causa.Codigo, causa.Mensagem)).Should().Equal(daTela.Select(static causa => (causa.Codigo, causa.Mensagem)));
    }

    [Theory(DisplayName = "Com prova presencial, atendimento vazio ou ausente fica pendente na tela e no documento")]
    [InlineData(false)]
    [InlineData(true)]
    public void AtendimentoSemItens_ComProva_TelaEDocumento_PendemIgualmente(bool incluirBlocoVazio)
    {
        ProcessoDeParidade processo = Montar("conforme");
        processo.Processo.DefinirProvaPresencial(true, [new("1504208", "PA")], LimiteDeMunicipios).IsSuccess.Should().BeTrue();
        processo.Processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [], []).Value!).IsSuccess.Should().BeTrue();
        ConfiguracaoLida lida = Ler(processo, documento =>
        {
            if (incluirBlocoVazio) documento["atendimento"] = new JsonObject();
            return documento;
        });
        IReadOnlyList<ItemConformidade> tela = ChecklistDeConformidade.AvaliarConformidade(processo.Processo.Declaracao(), CadastrosDaTela(processo));
        IReadOnlyList<ItemConformidade> documento = ChecklistDeConformidade.AvaliarConformidade(lida.Configuracao, CadastrosDoDocumento(processo, lida));
        documento.Should().Equal(tela);
        documento.Should().ContainSingle(item => item.Codigo == "atendimento_especializado_ausente" && !item.Ok);
    }

    [Theory(DisplayName = "Sem prova presencial, atendimento vazio ou ausente é aceito na tela e no documento")]
    [InlineData(false)]
    [InlineData(true)]
    public void AtendimentoSemItens_SemProva_TelaEDocumento_Conformes(bool incluirBlocoVazio)
    {
        ProcessoDeParidade processo = Montar("conforme");
        processo.Processo.DefinirProvaPresencial(false, [], LimiteDeMunicipios).IsSuccess.Should().BeTrue();
        processo.Processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar([], [], []).Value!).IsSuccess.Should().BeTrue();
        ConfiguracaoLida lida = Ler(processo, documento =>
        {
            if (incluirBlocoVazio) documento["atendimento"] = new JsonObject();
            return documento;
        });
        IReadOnlyList<ItemConformidade> tela = ChecklistDeConformidade.AvaliarConformidade(processo.Processo.Declaracao(), CadastrosDaTela(processo));
        IReadOnlyList<ItemConformidade> documento = ChecklistDeConformidade.AvaliarConformidade(lida.Configuracao, CadastrosDoDocumento(processo, lida));
        documento.Should().Equal(tela);
        documento.Should().ContainSingle(item => item.Codigo == "atendimento_especializado_ausente" && item.Ok);
    }

    [Theory(DisplayName = "Cada espécie de item ofertado deixa o atendimento conforme na tela e no documento")]
    [InlineData("condicao")]
    [InlineData("recurso")]
    [InlineData("deficiencia")]
    public void AtendimentoComOferta_TelaEDocumento_Conformes(string especie)
    {
        ProcessoDeParidade processo = Montar("conforme");
        processo.Processo.DefinirProvaPresencial(true, [new("1504208", "PA")], LimiteDeMunicipios).IsSuccess.Should().BeTrue();
        processo.Processo.DefinirAtendimentoEspecializado(AtendimentoComOferta(especie)).IsSuccess.Should().BeTrue();
        ConfiguracaoLida lida = Ler(processo, static documento => documento);
        ConferirOfertaLida(lida.Configuracao.Vagas.AtendimentoEspecializado!, especie);
        IReadOnlyList<ItemConformidade> tela = ChecklistDeConformidade.AvaliarConformidade(processo.Processo.Declaracao(), CadastrosDaTela(processo));
        IReadOnlyList<ItemConformidade> documento = ChecklistDeConformidade.AvaliarConformidade(lida.Configuracao, CadastrosDoDocumento(processo, lida));
        documento.Should().Equal(tela);
        documento.Should().ContainSingle(item => item.Codigo == "atendimento_especializado_ausente" && item.Ok);
    }

    private static void ConferirOfertaLida(AtendimentoEspecializado atendimento, string especie)
    {
        switch (especie)
        {
            case "condicao": atendimento.Condicoes.Should().Contain(item => item.CondicaoCodigo == "LACTANTE"); break;
            case "recurso": atendimento.Recursos.Should().Contain(item => item.RecursoCodigo == "LEDOR"); break;
            case "deficiencia": atendimento.TiposDeficiencia.Should().Contain(item => item.TipoDeficienciaCodigo == "VISUAL"); break;
            default: throw new ArgumentOutOfRangeException(nameof(especie));
        }
    }

    private static AtendimentoEspecializado AtendimentoComOferta(string especie) => especie switch
    {
        "condicao" => AtendimentoEspecializado.Criar([CondicaoOfertada.Criar(Guid.CreateVersion7(), "LACTANTE", "Lactante")], [], []).Value!,
        "recurso" => AtendimentoEspecializado.Criar([], [RecursoOfertado.Criar(Guid.CreateVersion7(), "LEDOR", "Ledor")], []).Value!,
        _ => AtendimentoEspecializado.Criar([CondicaoOfertada.Criar(Guid.CreateVersion7(), "PCD", "PcD")], [],
            [DeficienciaAtendida.Criar(Guid.CreateVersion7(), "VISUAL", "Visual")]).Value!,
    };

    private static CausaDoCampo[] CausasDaTela(ProcessoDeParidade processo)
    {
        ConfiguracaoDeclarada declarada = processo.Processo.Declaracao();

        return NoDocumento(ConfiguracaoAptaACongelar.Conferir(processo.Processo.Id, declarada, CadastrosDaTela(processo)).Errors, declarada);
    }

    private static CausaDoCampo[] CausasDoDocumento(ProcessoDeParidade processo, Func<JsonObject, JsonObject> alterar)
    {
        ConfiguracaoLida lida = Ler(processo, alterar);
        Result<ConfiguracaoAptaACongelar> conferida = ConfiguracaoAptaACongelar.Conferir(processo.Processo.Id, lida.Configuracao, CadastrosDoDocumento(processo, lida));

        return NoDocumento(conferida.Errors, lida.Configuracao);
    }

    // A mesma conversão que a publicação faz: os identificadores se tiram antes do ponteiro, que troca a posição canônica pela de origem.
    private static CausaDoCampo[] NoDocumento(IReadOnlyList<FieldError> causas, ConfiguracaoDeclarada configuracao) =>
    [
        .. PonteiroNoDocumento.Converter(IdentificacaoDosItensDaCausa.Identificar(causas, configuracao), configuracao.Origem)
            .Select(static causa => new CausaDoCampo(causa.Field, causa.Error.Code, causa.Error.Message)),
    ];

    private static ConfiguracaoLida Ler(ProcessoDeParidade processo, Func<JsonObject, JsonObject> alterar)
    {
        JsonObject documento = alterar(DocumentoDoProcessoDeTeste.Exportar(processo.Processo, processo.Motivos));

        return ConfiguracaoLida.Ler(
            DeclaracoesDoDocumentoLidas.De(documento), CadastrosCitadosDoProcessoDeTeste.Para(processo.Processo, processo.Motivos), NumeroDaVersao, LimiteDeMunicipios);
    }

    private static CadastrosDaConfiguracao CadastrosDaTela(ProcessoDeParidade processo) =>
        CadastrosDeTeste.Com(motivosEscolhidos: new MotivosEscolhidos(processo.Motivos, NumeroDaVersao)).ComRegrasDo(processo.Processo);

    // Só os motivos escolhidos mudam: os demais cadastros são os mesmos nos dois lados.
    private static CadastrosDaConfiguracao CadastrosDoDocumento(ProcessoDeParidade processo, ConfiguracaoLida lida) =>
        CadastrosDaTela(processo).ComMotivosEscolhidos(new MotivosEscolhidos(lida.MotivosEscolhidos, NumeroDaVersao));

    private static JsonObject InvertendoOsMotivos(JsonObject documento)
    {
        JsonArray motivos = documento["motivosDeDecisao"]!.AsArray();
        JsonNode[] invertidos = [.. motivos.Select(static motivo => motivo!.DeepClone())];
        (invertidos[0], invertidos[1]) = (invertidos[1], invertidos[0]);
        motivos.Clear();
        foreach (JsonNode motivo in invertidos)
        {
            motivos.Add(motivo);
        }

        return documento;
    }

    private static ProcessoDeParidade Montar(string cenario) => cenario switch
    {
        "sem etapas" => ComOEfeito(ProcessoConformeFactory.Criar(), static processo => processo.DefinirEtapas([], new([]))),
        "sem taxa declarada" => ComOMotivoDaHomologacao(ProcessoConformeFactory.Criar(declararTaxa: false)),
        "motivo desativado depois de escolhido" => ComOMotivoDesativado(),
        "prova presencial sem município" => ComOEfeito(ProcessoConformeFactory.Criar(), static processo => processo.DefinirProvaPresencial(true, [], LimiteDeMunicipios)),
        "importação por completar" => ComAImportacaoPorCompletar(),
        _ => ComOMotivoDaHomologacao(ProcessoConformeFactory.Criar()),
    };

    private static ProcessoDeParidade ComOEfeito(ProcessoSeletivo processo, Func<ProcessoSeletivo, Result> mudar)
    {
        mudar(processo).IsSuccess.Should().BeTrue();

        return ComOMotivoDaHomologacao(processo);
    }

    private static ProcessoDeParidade ComAImportacaoPorCompletar()
    {
        ProcessoSeletivo processo = ProcessoDaImportacaoDeTeste.ImportadoConforme();
        processo.RemoverFormulario(PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();

        return ComOEfeito(processo, static importado => importado.DefinirImportacaoDoResultado(ProcessoDaImportacaoDeTeste.UmRelatorio, null));
    }

    private static ProcessoDeParidade ComOMotivoDesativado()
    {
        // A condição do INEP sem etapa de nota do ENEM é recusada à parte; a recusa do motivo desativado é a que este cenário compara.
        ProcessoSeletivo comCondicao = ProcessoConformeFactory.Criar(fase: ProcessoConformeFactory.FaseConforme(comConfirmacaoDoInep: true));
        ProcessoDeParidade processo = ComOMotivoDaHomologacao(comCondicao);
        processo.Motivos.Single(m => m.Escolhido.Sentido == SentidoDoMotivo.Desfavoravel).Origem!.Desativar().IsSuccess.Should().BeTrue();

        return processo;
    }

    private static ProcessoDeParidade ComDoisMotivosOSegundoDesativado()
    {
        ProcessoSeletivo processo = ProcessoConformeFactory.Criar();
        FaseCronograma fase = processo.CronogramaFases.Single();
        MotivoDeDecisao outraOrigem = MotivosDaHomologacaoDeTeste.NovaOrigem("P_OUTRO_MOTIVO");
        MotivoEscolhidoComOrigem outro = new(MotivosDaHomologacaoDeTeste.Escolher(processo, fase, outraOrigem), outraOrigem);
        IReadOnlyList<MotivoEscolhidoComOrigem> motivos = [.. MotivosDeDecisaoDoProcessoDeTeste.Escolha(processo), outro];
        outraOrigem.Desativar().IsSuccess.Should().BeTrue();

        return new(processo, motivos);
    }

    private static ProcessoDeParidade ComOMotivoDaHomologacao(ProcessoSeletivo processo) =>
        new(processo, MotivosDeDecisaoDoProcessoDeTeste.Escolha(processo));

    private sealed record ProcessoDeParidade(ProcessoSeletivo Processo, IReadOnlyList<MotivoEscolhidoComOrigem> Motivos);

    private sealed record CausaDoCampo(string? Campo, string Codigo, string Mensagem);
}
