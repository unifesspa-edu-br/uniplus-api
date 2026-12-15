namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class AprovacaoDaProtecaoDasBancasTests
{
    private static readonly JsonElement Qualquer = JsonSerializer.SerializeToElement("QUALQUER");

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CondicaoDeItemDaBanca_ExigeAprovacaoSomenteDoDadoCitado(bool aprovada)
    {
        ProcessoSeletivo processo = ProcessoComItemDeBanca();
        DadoCandidatoView[] dados = [Dado("DADO_BANCA", OrigemDado.Declarado, aprovada), Dado("SEXO", OrigemDado.Declarado, false)];
        Result resultado = ConferenciaDaAprovacaoDaProtecao.Conferir(processo, new Dictionary<Guid, TipoDocumentoView>(), dados);
        resultado.IsSuccess.Should().Be(aprovada);
        if (!aprovada) resultado.Errors.Select(static erro => erro.Origem).Should().Equal("DADO_BANCA");
    }

    private static ProcessoSeletivo ProcessoComItemDeBanca()
    {
        ChaveLocal chave = ChaveLocal.Criar("banca").Value;
        BancaRequerida banca = BancaRequerida.Criar(chave, TiposDeBancaCopiadosDeTeste.De(TipoDeBanca.AnaliseDocumental), []);
        FaseCronograma fase = FaseComBanca(banca);
        ProcessoSeletivo processo = ProcessoSeletivo.Criar("PS", TiposDeProcessoDeTeste.Sisu, OrigemCandidatos.ImportacaoExterna, Guid.NewGuid(),
            UnidadeAdministradoraSnapshot.Criar("CEPS", "CEPS", "ceps", "Centro de Processos Seletivos", "ADMINISTRATIVA").Value!,
            LocalidadeRegente.Criar("1504208", "Marabá", "PA").Value!, identificadorLegivel: IdentificadoresDeTeste.Novo());
        CondicaoDnf condicao = CondicaoDnf.Criar("DADO_BANCA", Operador.Igual, Qualquer).Value!;
        PredicadoDnf predicado = PredicadoDnf.CriarDeCondicoesAgrupadas([(1, condicao)]).Value!;
        ItemDeConferencia item = ItemDeConferencia.Criar(ChaveLocal.Criar("item").Value, "Verificar", 1, predicado);
        ItemDeConferencia geral = ItemDeConferencia.Criar(ChaveLocal.Criar("geral").Value, "Verificar outro item", 2);
        processo.DefinirCronogramaFases([fase], [], new([new(chave, null, [item, geral])])).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static FaseCronograma FaseComBanca(BancaRequerida banca) => FaseCronograma.Criar(ChaveLocal.Criar("fase").Value,
        OrigensDoTipoDeFaseDeTeste.Da(Guid.NewGuid(), "INSCRICAO", OrigemDataFase.NaExecucao, agrupaEtapas: false,
            permitePedidoDeReenvio: false, coletaInscricao: false, coletaSolicitacaoIsencao: false),
        new DecisoesDeCronogramaDaFase(1, Inicio: null, Fim: null, UnidadeResponsavel: UnidadesDeTeste.Ceps),
        new PublicacoesDaFase(Produtos: [], RegraRecurso: null), bancasRequeridas: [banca]).Value!;

    private static DadoCandidatoView Dado(string codigo, OrigemDado origem, bool aprovada) => new(
        Guid.CreateVersion7(), codigo, codigo, "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(origem), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico), null, "INSCRICAO",
        origem == OrigemDado.Calculado ? $"REGRA_DE_CALCULO:{codigo}" : $"CAMPO_FORMULARIO:{codigo}", null, CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), Ativo: true,
        ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade,
        ProtecaoAprovada: aprovada)
    { Dependencias = [] };
}
