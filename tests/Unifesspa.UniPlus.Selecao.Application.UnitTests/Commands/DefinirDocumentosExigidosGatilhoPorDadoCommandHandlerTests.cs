namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ApoioDosDocumentosExigidos;

/// <summary>
/// O gatilho da exigência por dado do candidato: o dado escalar é resolvido pelo processo, a faixa etária depende da data de nascimento, a modalidade precisa estar ofertada e o tipo de deficiência usa o código do cadastro.
/// </summary>
public sealed class DefinirDocumentosExigidosGatilhoPorDadoCommandHandlerTests
{
    [Fact(DisplayName = "Handle com gatilho válido (dado escalar) resolve o vocabulário e persiste a condição")]
    public async Task Handle_GatilhoValidoEscalar_PersisteCondicao()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([DadoSexo()]);
        ColetarDado(cenario.Processo, "SEXO", TipoDeCampo.EscolhaUnica);

        Result resultado = await cenario.DefinirAsync(cenario.ItemCondicional(new(0, "SEXO", "IGUAL", "\"MASCULINO\"")));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        DocumentoExigido exigencia = cenario.Processo.DocumentosExigidos.Should().ContainSingle().Which;
        exigencia.Condicoes.Should().ContainSingle(c => c.Dado == "SEXO");
    }

    /// <summary>
    /// Um gatilho que cita dado que o processo não resolve nunca se aplica a candidato nenhum:
    /// o dado fica indeterminado, e a exigência, pendente para sempre. Recusar é melhor que
    /// aceitar uma configuração que parece funcionar e não funciona. Aqui o dado existe no
    /// catálogo, mas o processo não o coleta.
    /// </summary>
    [Fact(DisplayName = "Gatilho que cita dado não resolvido pelo processo é recusado")]
    public async Task Handle_GatilhoDadoNaoResolvidoPeloProcesso_Recusa()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([DadoSexo()]);

        Result resultado = await cenario.DefinirAsync(cenario.ItemCondicional(new(0, "SEXO", "IGUAL", "\"MASCULINO\"")));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("PredicadoDnf.DadoNaoColetadoPeloProcesso");
    }

    /// <summary>
    /// A faixa etária é calculada pelo sistema da data de nascimento (dependência declarada pelo
    /// mecanismo do derivado): o gatilho que a cita só é aceito quando o processo coleta a data de
    /// nascimento — sem ela, a faixa etária nunca se resolve.
    /// </summary>
    [Theory(DisplayName = "Gatilho por faixa etária é aceito só quando o processo coleta a data de nascimento")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_GatilhoPorFaixaEtaria_DependeDaDataDeNascimento(bool coletaDataDeNascimento)
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([DadoFaixaEtaria()]);
        if (coletaDataDeNascimento)
        {
            ColetarDataDeNascimento(cenario.Processo);
        }

        Result resultado = await cenario.DefinirAsync(cenario.ItemCondicional(new(0, "FAIXA_ETARIA", "MAIOR_IGUAL", "18")));

        resultado.IsSuccess.Should().Be(coletaDataDeNascimento, resultado.Error?.Message);
    }

    [Fact(DisplayName = "Handle com gatilho de dado desconhecido retorna PredicadoDnf.DadoDesconhecido")]
    public async Task Handle_GatilhoDadoDesconhecido_RetornaErroNomeado()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([]);

        Result resultado = await cenario.DefinirAsync(cenario.ItemCondicional(new(0, "DADO_INEXISTENTE", "IGUAL", "\"X\"")));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("PredicadoDnf.DadoDesconhecido");
    }

    /// <summary>
    /// O processo oferta só a ampla concorrência. Sem modalidade ofertada, o processo não deriva a
    /// modalidade e a recusa seria outra: ofertar a ampla é o que deixa este teste chegar à
    /// conferência que ele de dado mede — o valor contra o domínio ofertado.
    /// </summary>
    [Fact(DisplayName = "CA-03: gatilho por MODALIDADE não ofertada pelo processo é recusado (integridade referencial)")]
    public async Task Handle_GatilhoModalidadeNaoOfertada_RetornaErroNomeado()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([DadoModalidade()]);
        OfertarAmplaConcorrencia(cenario.Processo);

        Result resultado = await cenario.DefinirAsync(cenario.ItemCondicional(new(0, "MODALIDADE", "IGUAL", "\"LB_PPI\"")));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("PredicadoDnf.ValorForaDoDominio");
    }

    /// <summary>O processo não oferece atendimento especializado: o atendimento especializado é nulo.</summary>
    [Fact(DisplayName = "Gatilho por TIPO_DEFICIENCIA aceita tipo do cadastro sem o processo oferecer atendimento especializado")]
    public async Task Handle_GatilhoTipoDeficienciaDoCadastroSemOferta_PersisteCondicao()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([DadoTipoDeficiencia()]);
        ColetarDado(cenario.Processo, "TIPO_DEFICIENCIA", TipoDeCampo.EscolhaUnica);

        Result resultado = await cenario.DefinirAsync(cenario.ItemCondicional(new(0, "TIPO_DEFICIENCIA", "IGUAL", "\"TEA\"")));

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        DocumentoExigido exigencia = cenario.Processo.DocumentosExigidos.Should().ContainSingle().Which;
        exigencia.Condicoes.Should().ContainSingle(c => c.Dado == "TIPO_DEFICIENCIA");
    }

    /// <summary>
    /// O valor de domínio do tipo de deficiência é o código do cadastro; o nome é só o rótulo,
    /// e renomeá-lo não invalida condição existente.
    /// </summary>
    [Fact(DisplayName = "Gatilho por TIPO_DEFICIENCIA usa o código do tipo, não o nome de exibição")]
    public async Task Handle_GatilhoTipoDeficiencia_UsaCodigoNaoNome()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([DadoTipoDeficiencia()]);
        ColetarDado(cenario.Processo, "TIPO_DEFICIENCIA", TipoDeCampo.EscolhaUnica);

        Result resultado = await cenario.DefinirAsync(cenario.ItemCondicional(new(0, "TIPO_DEFICIENCIA", "IGUAL", "\"DEFICIENCIA_VISUAL\"")));

        resultado.IsSuccess.Should().BeTrue("o código do tipo no cadastro é o valor de domínio");
    }

    /// <summary>A contraprova: se o domínio viesse do nome, este cenário passaria.</summary>
    [Fact(DisplayName = "Gatilho por TIPO_DEFICIENCIA com o nome de exibição é recusado")]
    public async Task Handle_GatilhoTipoDeficienciaPeloNome_Recusa()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([DadoTipoDeficiencia()]);

        Result resultado = await cenario.DefinirAsync(cenario.ItemCondicional(new(0, "TIPO_DEFICIENCIA", "IGUAL", "\"Deficiência visual\"")));

        resultado.IsFailure.Should().BeTrue("o nome é rótulo de exibição, não valor de domínio");
    }

    /// <summary>O processo não oferece atendimento especializado: o atendimento especializado é nulo.</summary>
    [Fact(DisplayName = "Gatilho por TIPO_DEFICIENCIA fora do cadastro de tipos de deficiência é recusado (integridade referencial)")]
    public async Task Handle_GatilhoTipoDeficienciaForaDoCadastro_RetornaErroNomeado()
    {
        CenarioDaExigencia cenario = ProcessoComUmaFase([DadoTipoDeficiencia()]);
        ColetarDado(cenario.Processo, "TIPO_DEFICIENCIA", TipoDeCampo.EscolhaUnica);

        Result resultado = await cenario.DefinirAsync(cenario.ItemCondicional(new(0, "TIPO_DEFICIENCIA", "IGUAL", "\"NANISMO\"")));

        resultado.IsFailure.Should().BeTrue();
        resultado.Error!.Code.Should().Be("PredicadoDnf.ValorForaDoDominio");
    }

    private static void ColetarDataDeNascimento(ProcessoSeletivo processo) =>
        processo.DefinirItens(
            [DadoColetadoDeTeste.Coletando("DATA_NASCIMENTO", 0)
                .ComRotulo("Data de nascimento")
                .DoTipo(TipoDeCampo.Data)
                .ComObrigatoriedade(Obrigatoriedade.Sempre)
                .Construir()])
            .IsSuccess.Should().BeTrue();

    private static DadoCandidatoView DadoSexo() => new(
        Guid.CreateVersion7(), "SEXO", "Sexo", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Declarado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
        ["MASCULINO", "FEMININO", "INTERSEXO"], "INSCRICAO", "CAMPO_FORMULARIO:SEXO", null, CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Catalogo), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    private static DadoCandidatoView DadoModalidade() => new(
        Guid.CreateVersion7(), "MODALIDADE", "Modalidade de concorrência", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Opcao), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.VariosValores), null,
        "INSCRICAO", "REGRA_DE_CALCULO:MODALIDADE", null, CodigoComRotulo<FonteValoresDado>.De(FonteValoresDado.Modalidade), Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    /// <summary>A faixa etária como o catálogo a publica: derivada, por atributo do candidato.</summary>
    private static DadoCandidatoView DadoFaixaEtaria() => new(
        Guid.CreateVersion7(), "FAIXA_ETARIA", "Faixa etária", "Descrição do dado.", CodigoComRotulo<TipoDoDado>.De(TipoDoDado.Numerico), CodigoComRotulo<OrigemDado>.De(OrigemDado.Calculado), CodigoComRotulo<QuantidadeDeValores>.De(QuantidadeDeValores.ValorUnico),
        null, "INSCRICAO", "ATRIBUTO_CANDIDATO:FAIXA_ETARIA", null, null, Ativo: true, ClassificacaoProtecao: CodigoComRotulo<ClassificacaoDeProtecao>.De(CatalogoDe<ClassificacaoDeProtecao>.Obter("PESSOAL")), HipoteseLegal: CodigoComRotulo<HipoteseLegalTratamento>.De(CatalogoDe<HipoteseLegalTratamento>.Obter(ProtecaoDoDadoDeTeste.HipoteseLegal)), FinalidadeTratamento: ProtecaoDoDadoDeTeste.Finalidade, ProtecaoAprovada: true)
    { Dependencias = [] };

    /// <summary>
    /// Oferta só a ampla concorrência. É o que torna um gatilho por modalidade resolvível: a
    /// modalidade de um candidato é derivada das modalidades ofertadas, não perguntada.
    /// </summary>
    private static void OfertarAmplaConcorrencia(ProcessoSeletivo processo) =>
        processo.DefinirDistribuicaoVagas([ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia()], DadosDeModalidadeDeTeste.DoCatalogo)
            .IsSuccess.Should().BeTrue();
}
