namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.MotivosDeDecisao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;

/// <summary>A ordem dos motivos na exportação, definida uma vez e seguida pela posição que as recusas apontam.</summary>
public sealed class OrdemDosMotivosNaExportacaoTests
{
    private const int VersaoQueNasce = 2;
    private const string EComAcentoComposto = "É_A";
    private const string EComAcentoDecomposto = "É_A";

    private static readonly Guid Fase = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Etapa = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact(DisplayName = "A ordem compara o tipo, depois o código normalizado em NFC, depois o tipo do lugar e a identidade dele")]
    public void Ordenar_TiposCodigosELugares_SegueAChaveDaExportacao()
    {
        MotivoDeDecisaoDeclarado[] motivos =
        [
            Declarado(TipoMotivoDeDecisao.IsencaoDaTaxa, "Z_A", LugarDaDecisao.DaFase(Fase)),
            Declarado(TipoMotivoDeDecisao.IsencaoDaTaxa, EComAcentoDecomposto, LugarDaDecisao.DaFase(Fase)),
            Declarado(TipoMotivoDeDecisao.IsencaoDaTaxa, EComAcentoComposto, LugarDaDecisao.DaEtapa(Etapa)),
            Declarado(TipoMotivoDeDecisao.AnaliseDocumental, "Z_A", LugarDaDecisao.DaFase(Fase)),
        ];

        MotivoDeDecisaoDeclarado[] ordenados = Ordenados(motivos);

        ordenados.Select(static m => OrdemDosMotivosNaExportacao.TipoDoLugar(m.Lugar)).Should().Equal("FASE", "FASE", "ETAPA", "FASE");
        ordenados.Select(static m => m.Tipo).Should().Equal(
            TipoMotivoDeDecisao.AnaliseDocumental, TipoMotivoDeDecisao.IsencaoDaTaxa, TipoMotivoDeDecisao.IsencaoDaTaxa, TipoMotivoDeDecisao.IsencaoDaTaxa);
        ordenados.Select(static m => m.Codigo).Skip(1).Should().Equal("Z_A", EComAcentoComposto, EComAcentoDecomposto);
    }

    [Fact(DisplayName = "Dois lugares do mesmo tipo empatados nas chaves anteriores saem pela identidade do lugar")]
    public void Ordenar_LugaresDoMesmoTipoEmpatados_DesempataPelaIdentidade()
    {
        Guid menor = Guid.Parse("00000000-0000-0000-0000-00000000000a");
        Guid maior = Guid.Parse("ffffffff-ffff-ffff-ffff-fffffffffff0");
        MotivoDeDecisaoDeclarado[] motivos =
        [
            Declarado(TipoMotivoDeDecisao.IsencaoDaTaxa, "A_A", LugarDaDecisao.DaFase(maior)),
            Declarado(TipoMotivoDeDecisao.IsencaoDaTaxa, "A_A", LugarDaDecisao.DaFase(menor)),
        ];

        MotivoDeDecisaoDeclarado[] ordenados = Ordenados(motivos);

        ordenados.Select(static m => OrdemDosMotivosNaExportacao.IdDoLugar(m.Lugar)).Should().Equal(menor, maior);
    }

    [Fact(DisplayName = "A posição que a recusa aponta é a da ordem da exportação, de tipos e códigos diferentes")]
    public void Desativados_TiposECodigosDiferentes_ApontaAPosicaoDaOrdemDaExportacao()
    {
        ProcessoSeletivo processo = ProcessoParaMotivos.Rascunho();
        MotivoEscolhidoComOrigem[] escolhidos = DesativadosEmTiposELugaresDiferentes(processo);

        List<FieldError> recusas = [.. new MotivosEscolhidos(escolhidos, VersaoQueNasce).Desativados(ProcessoParaMotivos.Lugares(processo))];

        string[] naOrdemDaExportacao = ["Z_UM", "A_TRES", "B_DOIS"];
        foreach (string codigo in naOrdemDaExportacao)
        {
            recusas.Single(r => r.Error.Message.Contains(codigo, StringComparison.Ordinal)).Field
                .Should().Be($"motivosDeDecisao[{Array.IndexOf(naOrdemDaExportacao, codigo)}]");
        }
    }

    private static MotivoEscolhidoComOrigem[] DesativadosEmTiposELugaresDiferentes(ProcessoSeletivo processo)
    {
        LugarDaDecisao fase = ProcessoParaMotivos.LugarDaFase(processo, "INSCRICAO");
        LugarDaDecisao etapa = ProcessoParaMotivos.LugarDaEtapa(processo, "Prova objetiva");

        return
        [
            Desativado(processo, fase, TipoMotivoDeDecisao.IsencaoDaTaxa, "B_DOIS"),
            Desativado(processo, etapa, TipoMotivoDeDecisao.IsencaoDaTaxa, "A_TRES"),
            Desativado(processo, fase, TipoMotivoDeDecisao.AnaliseDocumental, "Z_UM"),
        ];
    }

    private static MotivoDeDecisaoDeclarado[] Ordenados(MotivoDeDecisaoDeclarado[] motivos) =>
    [
        .. OrdemDosMotivosNaExportacao.Ordenar(motivos, static m => m.Tipo, static m => m.Codigo, static m => m.Lugar),
    ];

    private static MotivoDeDecisaoDeclarado Declarado(TipoMotivoDeDecisao tipo, string codigo, LugarDaDecisao lugar) => new()
    {
        Tipo = tipo,
        Codigo = codigo,
        Lugar = lugar,
        Descricao = "Descrição",
        Sentido = SentidoDoMotivo.Favoravel,
        VersaoDeEntrada = 1,
    };

    private static MotivoEscolhidoComOrigem Desativado(ProcessoSeletivo processo, LugarDaDecisao lugar, TipoMotivoDeDecisao tipo, string codigo)
    {
        MotivoDeDecisao origem = ProcessoParaMotivos.Motivo(tipo, codigo, SentidoDoMotivo.Favoravel, subclassificacao: tipo == TipoMotivoDeDecisao.IsencaoDaTaxa ? "CADASTRO_UNICO" : null);
        MotivoEscolhidoComOrigem escolhido = new(ProcessoParaMotivos.Escolha(processo, lugar, origem, VersaoQueNasce), origem);
        origem.Desativar();

        return escolhido;
    }
}
