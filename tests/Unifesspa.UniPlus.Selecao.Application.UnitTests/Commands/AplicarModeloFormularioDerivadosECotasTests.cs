namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Errors;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

/// <summary>
/// As regras de derivação que a cópia do modelo traz do catálogo: o derivado citado recebe a regra padrão,
/// o já configurado fica como está, o sem regra é recusado, e o que depende da oferta de vagas pede a
/// distribuição antes.
/// </summary>
public sealed class AplicarModeloFormularioDerivadosECotasTests
{
    private readonly CenarioDaAplicacaoDoModeloDeFormulario _cenario = new();

    [Fact(DisplayName = "O derivado que a cópia cita recebe as regras padrão do catálogo; o já configurado fica como está")]
    public async Task Handle_DerivadoCitado_CopiaOuMantem()
    {
        DadoColetadoInput exibido = ItemQueCita(Item("CERTIFICADO", 1), "PERFIL", "ALGUM_DE", new[] { "A" });

        Result<AplicacaoDeModeloDto> copia = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("QUILOMBOLA", 0), exibido]));
        Result<AplicacaoDeModeloDto> reaplicacao = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("QUILOMBOLA", 0), exibido]));

        copia.IsSuccess.Should().BeTrue(copia.Error?.Message);
        copia.Value!.DerivacoesCopiadas.Should().Equal("PERFIL");
        reaplicacao.Value!.DerivacoesMantidas.Should().Equal("PERFIL");
        _cenario.Processo.RegrasDerivacao.Should().ContainSingle().Which.CodigoDado.Should().Be("PERFIL");
    }

    [Fact(DisplayName = "O derivado booleano citado é copiado com as regras padrão, que não contribuem código")]
    public async Task Handle_DerivadoBooleanoCitado_CopiaAsRegrasPadrao()
    {
        DadoColetadoInput porFlag = ItemQueCita(Item("CERTIFICADO", 1), "FLAG", "IGUAL", true);

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("QUILOMBOLA", 0), porFlag]));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        _cenario.Processo.RegrasDerivacao.Should().ContainSingle().Which.Booleano.Should().BeTrue();
    }

    [Fact(DisplayName = "Derivado sem regra padrão nem configuração é recusado")]
    public async Task Handle_DerivadoSemRegra_Recusa()
    {
        DadoColetadoInput porSemRegra = ItemQueCita(Item("CERTIFICADO", 1, "ESCOLHA_UNICA"), "SEM_REGRA", "ALGUM_DE", new[] { "X" });

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("QUILOMBOLA", 0), porSemRegra]));

        resultado.Errors.Select(static e => e.Error.Code).Should().Contain(AplicacaoDeModeloErrorCodes.DerivadoSemRegra);
        FieldError recusa = resultado.Errors.Single(static e => e.Error.Code == AplicacaoDeModeloErrorCodes.DerivadoSemRegra);
        recusa.Field.Should().EndWith("modelo");
        recusa.Origem.Should().Be("SEM_REGRA");
        recusa.Error.Message.Should().NotContain("SEM_REGRA").And.Contain("'Sem regra'").And.Contain("dado calculado").And.Contain("módulo Configuração").And.Contain("Regras padrão").And.Contain("cadastre a regra padrão").And.Contain("aplique o modelo de novo").And.NotContain("no processo antes");
    }

    [Fact(DisplayName = "Com duas derivações citadas, a recusa da segunda aponta o campo do modelo, com o dado nomeado pelo catálogo e o código fora do campo")]
    public async Task Handle_DuasDerivacoesASegundaSemRegra_RecusaNoCampoDoModelo()
    {
        DadoColetadoInput porPerfil = ItemQueCita(Item("CERTIFICADO", 1), "PERFIL", "ALGUM_DE", new[] { "A" });
        DadoColetadoInput porSemRegra = ItemQueCita(Item("QUILOMBOLA", 0, "ESCOLHA_UNICA"), "SEM_REGRA", "ALGUM_DE", new[] { "X" });

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [porSemRegra, porPerfil]));

        FieldError recusa = resultado.Errors.Single(static e => e.Error.Code == AplicacaoDeModeloErrorCodes.DerivadoSemRegra);
        recusa.Field.Should().EndWith("modelo").And.NotContain("SEM_REGRA").And.NotContain("PERFIL");
        recusa.Origem.Should().Be("SEM_REGRA");
        recusa.Error.Message.Should().Contain("'Sem regra'").And.NotContain("SEM_REGRA");
    }

    [Fact(DisplayName = "Os valores desativados no catálogo citados nas regras são recusados juntos, como vínculo novo")]
    public async Task Handle_ValoresDesativadosNasRegras_RecusaTodos()
    {
        DadoColetadoInput porAmarela = ItemQueCita(Item("QUILOMBOLA", 1), "COR_RACA", "IGUAL", "AMARELA");
        DadoColetadoInput porIndigena = ItemQueCita(Item("CERTIFICADO", 2), "COR_RACA", "IGUAL", "INDIGENA");

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(
            PapelDoFormularioDeTeste.Habilitacao, Modelo(PapelDoFormularioDeTeste.Habilitacao, [Item("COR_RACA", 0, "ESCOLHA_UNICA"), porAmarela, porIndigena]));

        resultado.Errors.Select(static e => e.Error.Code).Should().Equal(VinculoCatalogoErrorCodes.ValorDesativado, VinculoCatalogoErrorCodes.ValorDesativado);
    }

    [Fact(DisplayName = "A modalidade citada pela regra padrão de um derivado também pede a distribuição de vagas antes")]
    public async Task Handle_ModalidadePelaRegraPadrao_PedeADistribuicao()
    {
        DadoColetadoInput porCotista = ItemQueCita(Item("QUILOMBOLA", 1), "COTISTA", "ALGUM_DE", new[] { "SIM" });

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0), porCotista]));

        resultado.Errors.Select(static e => e.Error.Code).Should().Contain(AplicacaoDeModeloErrorCodes.SemDistribuicaoDeVagas);
    }

    [Fact(DisplayName = "Modelo que cita a modalidade num processo sem distribuição de vagas pede a distribuição antes")]
    public async Task Handle_ModalidadeSemDistribuicaoDeVagas_PedeADistribuicao()
    {
        DadoColetadoInput porModalidade = ItemQueCita(Item("QUILOMBOLA", 1), "MODALIDADE", "ALGUM_DE", new[] { "AC" });

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0), porModalidade]));

        resultado.Errors.Select(static e => e.Error.Code).Should().Contain(AplicacaoDeModeloErrorCodes.SemDistribuicaoDeVagas);
    }

    [Fact(DisplayName = "Modelo que cita a opção pelas cotas num processo sem cota da lei ofertada é recusado, sem copiar a opção")]
    public async Task Handle_OpcaoPelasCotasSemCotaOfertada_Recusa()
    {
        _cenario.Ofertar(Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula));
        DadoColetadoInput porOpcao = ItemQueCita(Item("QUILOMBOLA", 1), OpcaoPelasCotasDaLei.Dado, "IGUAL", true);

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0), porOpcao]));

        resultado.Errors.Select(static e => e.Error.Code).Should().Contain(AplicacaoDeModeloErrorCodes.SemCotaDaLeiOfertada);
        FieldError recusa = resultado.Errors.Single(static e => e.Error.Code == AplicacaoDeModeloErrorCodes.SemCotaDaLeiOfertada);
        recusa.Field.Should().EndWith("modelo");
        recusa.Origem.Should().Be(OpcaoPelasCotasDaLei.Dado);
        recusa.Error.Message.Should().NotContain("OPTOU_PELAS_COTAS_DA_LEI").And.Contain("'Optou'").And.Contain("opção pelas cotas da lei");
        _cenario.Processo.RegrasDerivacao.Should().BeEmpty();
    }

    [Fact(DisplayName = "Com cota da lei ofertada, a opção pelas cotas vem da oferta e o que ela cita recebe a regra padrão")]
    public async Task Handle_OpcaoPelasCotasComCotaOfertada_CopiaODeQueElaDepende()
    {
        _cenario.Ofertar(
            Ofertada("AC", NaturezaLegalModalidade.Ampla, PredicadoDnf.SemClausula),
            Ofertada("LI_EP", NaturezaLegalModalidade.CotaReservada, Quando(OpcaoPelasCotasDaLei.Dado, true)));
        DadoColetadoInput porOpcao = ItemQueCita(Item("QUILOMBOLA", 2), OpcaoPelasCotasDaLei.Dado, "IGUAL", true);

        Result<AplicacaoDeModeloDto> resultado = await _cenario.AplicarAsync(Modelo(
            PapelDoFormularioDeTeste.Inscricao, [Item("CERTIFICADO", 0), Item(OpcaoPelasCotasDaLei.DadoConcorrerEscolaPublica, 1), porOpcao]));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.DerivacoesMantidas.Should().Contain(OpcaoPelasCotasDaLei.Dado);
        resultado.Value.DerivacoesCopiadas.Should().Equal(OrigemEscolar.DadoEgresso);
        _cenario.Processo.RegrasDerivacao.Select(static r => r.CodigoDado).Should().Equal(OrigemEscolar.DadoEgresso);
    }
}
