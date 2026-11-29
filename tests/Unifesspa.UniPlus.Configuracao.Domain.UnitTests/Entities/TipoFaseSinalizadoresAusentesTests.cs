namespace Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Configuracao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static Unifesspa.UniPlus.Configuracao.Domain.UnitTests.Entities.ApoioDosTestesDeTipoFase;

public sealed class TipoFaseSinalizadoresAusentesTests
{
    [Theory(DisplayName = "Sinalizador ausente é recusado com o campo e a orientação do próprio sinalizador")]
    [InlineData("agrupaEtapas", "Informe se o tipo de fase agrupa as etapas pontuadas.")]
    [InlineData("permitePedidoDeReenvio", "Informe se, nas fases deste tipo, quem analisa um documento pode pedir que a pessoa candidata o reenvie.")]
    [InlineData("coletaInscricao", "Informe se o tipo de fase coleta inscrições.")]
    [InlineData("coletaSolicitacaoIsencao", "Informe se o tipo de fase coleta a solicitação de isenção da taxa.")]
    [InlineData("organizadaEmChamadas", "Informe se o tipo de fase é organizada em chamadas.")]
    public void Criar_SinalizadorAusente_RecusaSoAqueleSinalizador(string campo, string orientacao)
    {
        Result<TipoFase> resultado = Criar(sinalizadores: SinalizadoresSem(campo));

        resultado.Errors.Should().ContainSingle();
        resultado.Errors[0].Field.Should().Be(campo);
        resultado.Errors[0].Error.Code.Should().Be(CodigosDeValidacao.Obrigatorio);
        resultado.Errors[0].Error.Message.Should().Be(orientacao);
    }

    [Fact(DisplayName = "Os cinco sinalizadores ausentes saem na ordem: agrupaEtapas, permitePedidoDeReenvio, coletaInscricao, coletaSolicitacaoIsencao, organizadaEmChamadas")]
    public void Criar_CincoSinalizadoresAusentes_RecusaNaOrdem()
    {
        Result<TipoFase> resultado = Criar(sinalizadores: new SinalizadoresInformados(null, null, null, null, null));

        resultado.Errors.Select(recusa => recusa.Field).Should().Equal(
            "agrupaEtapas", "permitePedidoDeReenvio", "coletaInscricao", "coletaSolicitacaoIsencao", "organizadaEmChamadas");
        resultado.Errors.Should().OnlyContain(recusa => recusa.Error.Code == CodigosDeValidacao.Obrigatorio);
    }

    [Fact(DisplayName = "Marca de isenção ausente na fase de isenção devolve só a ausência, sem a incoerência com o código")]
    public void Criar_MarcaDeIsencaoAusenteNaFaseDeIsencao_DevolveSoAAusencia()
    {
        Result<TipoFase> resultado = Criar(
            codigo: TipoFaseCatalogo.CodigoSolicitacaoIsencao,
            sinalizadores: Sinalizadores(coletaSolicitacaoIsencao: null));

        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("coletaSolicitacaoIsencao", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Inscrição ausente com a marca de isenção ligada não dispara a exclusividade")]
    public void Criar_InscricaoAusenteComIsencaoLigada_NaoDisparaAExclusividade()
    {
        Result<TipoFase> resultado = Criar(
            codigo: TipoFaseCatalogo.CodigoSolicitacaoIsencao,
            sinalizadores: Sinalizadores(coletaInscricao: null, coletaSolicitacaoIsencao: true));

        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("coletaInscricao", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Pedido de reenvio ausente com agrupar etapas ligado fora da avaliação recusa a ausência e depois a coerência com o código")]
    public void Criar_AusenciaComAgrupaEtapasForaDaAvaliacao_AcumulaAusenciaECoerencia()
    {
        Result<TipoFase> resultado = Criar(
            codigo: "HOMOLOGACAO_INSCRICOES",
            sinalizadores: Sinalizadores(agrupaEtapas: true, permitePedidoDeReenvio: null));

        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("permitePedidoDeReenvio", CodigosDeValidacao.Obrigatorio),
            ("agrupaEtapas", TipoFaseErrorCodes.AgrupaEtapasApenasAvaliacao));
    }

    [Fact(DisplayName = "Chamadas ausente com inscrição e isenção ligadas fora da fase de isenção recusa a ausência, a coerência com o código e a exclusividade, nesta ordem")]
    public void Criar_AusenciaComAsDuasColetasForaDaFaseDeIsencao_AcumulaAusenciaCoerenciaEExclusividade()
    {
        Result<TipoFase> resultado = Criar(
            codigo: "INSCRICAO",
            sinalizadores: Sinalizadores(coletaInscricao: true, coletaSolicitacaoIsencao: true, organizadaEmChamadas: null));

        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("organizadaEmChamadas", CodigosDeValidacao.Obrigatorio),
            ("coletaSolicitacaoIsencao", TipoFaseErrorCodes.SolicitacaoIsencaoApenasNaFaseDeIsencao),
            ("coletaSolicitacaoIsencao", TipoFaseErrorCodes.ColetaInscricaoEIsencaoMutuamenteExclusivas));
    }

    [Fact(DisplayName = "Chamadas ausente com as duas coletas na fase de isenção recusa a ausência e depois a exclusividade")]
    public void Criar_AusenciaComAsDuasColetasNaFaseDeIsencao_AcumulaAusenciaEExclusividade()
    {
        Result<TipoFase> resultado = Criar(
            codigo: TipoFaseCatalogo.CodigoSolicitacaoIsencao,
            sinalizadores: Sinalizadores(coletaInscricao: true, coletaSolicitacaoIsencao: true, organizadaEmChamadas: null));

        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("organizadaEmChamadas", CodigosDeValidacao.Obrigatorio),
            ("coletaSolicitacaoIsencao", TipoFaseErrorCodes.ColetaInscricaoEIsencaoMutuamenteExclusivas));
    }

    [Fact(DisplayName = "Nome vazio com sinalizador ausente recusa o nome primeiro")]
    public void Criar_NomeVazioESinalizadorAusente_RecusaONomePrimeiro()
    {
        Result<TipoFase> resultado = Criar(nome: " ", sinalizadores: Sinalizadores(organizadaEmChamadas: null));

        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("nome", TipoFaseErrorCodes.NomeObrigatorio),
            ("organizadaEmChamadas", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "Atualizar com sinalizador ausente é recusado e mantém os sinalizadores gravados")]
    public void Atualizar_SinalizadorAusente_RecusaEMantemOsGravados()
    {
        TipoFase fase = Criar(codigo: "INSCRICAO", sinalizadores: Sinalizadores(coletaInscricao: true)).Value!;
        SinalizadoresDaFase gravados = fase.Sinalizadores;

        Result resultado = fase.Atualizar("Inscrição", null, null, "NO_EDITAL", Sinalizadores(permitePedidoDeReenvio: null));

        resultado.Errors.Select(recusa => recusa.Field).Should().Equal("permitePedidoDeReenvio");
        fase.Sinalizadores.Should().BeSameAs(gravados);
    }

    [Fact(DisplayName = "Validar o que não depende do código recusa os cinco sinalizadores ausentes, na ordem")]
    public void ValidarOQueNaoDependeDoCodigo_CincoSinalizadoresAusentes_RecusaNaOrdem()
    {
        Result resultado = TipoFase.ValidarOQueNaoDependeDoCodigo(
            "Fase", null, null, "NO_EDITAL", new SinalizadoresInformados(null, null, null, null, null));

        resultado.Errors.Select(recusa => recusa.Field).Should().Equal(
            "agrupaEtapas", "permitePedidoDeReenvio", "coletaInscricao", "coletaSolicitacaoIsencao", "organizadaEmChamadas");
        resultado.Errors.Should().OnlyContain(recusa => recusa.Error.Code == CodigosDeValidacao.Obrigatorio);
    }

    [Fact(DisplayName = "Validar o que não depende do código recusa o pedido de reenvio ausente com a orientação dele")]
    public void ValidarOQueNaoDependeDoCodigo_PedidoDeReenvioAusente_Recusa()
    {
        Result resultado = TipoFase.ValidarOQueNaoDependeDoCodigo(
            "Fase", null, null, "NO_EDITAL", Sinalizadores(permitePedidoDeReenvio: null));

        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code, recusa.Error.Message)).Should().Equal(
            ("permitePedidoDeReenvio", CodigosDeValidacao.Obrigatorio, "Informe se, nas fases deste tipo, quem analisa um documento pode pedir que a pessoa candidata o reenvie."));
    }

    [Fact(DisplayName = "Validar o que não depende do código recusa o sinalizador ausente")]
    public void ValidarOQueNaoDependeDoCodigo_SinalizadorAusente_Recusa()
    {
        Result resultado = TipoFase.ValidarOQueNaoDependeDoCodigo(
            "Fase", null, null, "NO_EDITAL", Sinalizadores(agrupaEtapas: null));

        resultado.Errors.Select(recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            ("agrupaEtapas", CodigosDeValidacao.Obrigatorio));
    }

    private static SinalizadoresInformados SinalizadoresSem(string campo) =>
        campo switch
        {
            "agrupaEtapas" => Sinalizadores(agrupaEtapas: null),
            "permitePedidoDeReenvio" => Sinalizadores(permitePedidoDeReenvio: null),
            "coletaInscricao" => Sinalizadores(coletaInscricao: null),
            "coletaSolicitacaoIsencao" => Sinalizadores(coletaSolicitacaoIsencao: null),
            _ => Sinalizadores(organizadaEmChamadas: null),
        };
}
