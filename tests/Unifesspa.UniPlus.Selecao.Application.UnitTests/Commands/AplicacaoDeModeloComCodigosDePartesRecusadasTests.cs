namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.CenarioDaAplicacaoDoModeloDeFormulario;

public sealed class AplicacaoDeModeloComCodigosDePartesRecusadasTests
{
    [Fact]
    public async Task Handle_DoisGruposRecusadosComMesmoCodigoDeOutroFormulario_ApontaCadaPosicao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Processo.DefinirItens([DadoBooleanoJaColetado("CERTIFICADO", "Certificado")]).IsSuccess.Should().BeTrue();
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with { Codigo = "CERTIFICADO", Ocorrencias = null };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao,
            Modelo(PapelDoFormularioDeTeste.Habilitacao, [], grupos: [grupo, grupo]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            ("GrupoFormulario.OcorrenciasObrigatorias", "modelo.grupos[0].ocorrencias.minimo"),
            ("GrupoFormulario.OcorrenciasObrigatorias", "modelo.grupos[0].ocorrencias.incluiCandidato"),
            ("GrupoFormulario.OcorrenciasObrigatorias", "modelo.grupos[1].ocorrencias.minimo"),
            ("GrupoFormulario.OcorrenciasObrigatorias", "modelo.grupos[1].ocorrencias.incluiCandidato"),
            ("DadoColetado.DadoDuplicado", "modelo.grupos[0].codigo"),
            ("DadoColetado.DadoDuplicado", "modelo.grupos[1].codigo"),
            ("GrafoFormulario.OrdemDuplicada", null),
            ("GrafoFormulario.DadoDuplicado", null), ("GrafoFormulario.DadoDuplicado", null));
    }

    [Fact]
    public async Task Handle_GrupoAceitoERecusadoComMesmoCodigoDeOutroFormulario_ApontaCadaPosicao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Processo.DefinirItens([DadoBooleanoJaColetado("CERTIFICADO", "Certificado")]).IsSuccess.Should().BeTrue();
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with { Codigo = "CERTIFICADO" };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao,
            Modelo(PapelDoFormularioDeTeste.Habilitacao, [], grupos: [grupo, grupo with { Ocorrencias = null }]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            ("GrupoFormulario.OcorrenciasObrigatorias", "modelo.grupos[1].ocorrencias.minimo"),
            ("GrupoFormulario.OcorrenciasObrigatorias", "modelo.grupos[1].ocorrencias.incluiCandidato"),
            ("DadoColetado.DadoDuplicado", "modelo.grupos[0].codigo"),
            ("DadoColetado.DadoDuplicado", "modelo.grupos[1].codigo"),
            ("GrafoFormulario.OrdemDuplicada", null),
            ("GrafoFormulario.DadoDuplicado", null), ("GrafoFormulario.DadoDuplicado", null));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Handle_ItemTrazidoComOuSemOutraRecusa_NaoRecusaItem(bool outraRecusa)
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Processo.DefinirItens([DadoBooleanoJaColetado("CERTIFICADO", "Certificado")], papel: PapelDoFormularioDeTeste.Habilitacao).IsSuccess.Should().BeTrue();
        DadoColetadoInput[] itens = outraRecusa ? [Item("CERTIFICADO", 0), Montar("QUILOMBOLA", 1).DoTipo("INVALIDO").Construir()] : [Item("CERTIFICADO", 0)];
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(Modelo(PapelDoFormularioDeTeste.Inscricao, itens));
        resultado.Errors.Select(e => (e.Error.Code, e.Field)).Should().Equal(outraRecusa
            ? [("ItemFormulario.TipoDeCampoInvalido", "modelo.itens[1].apresentacao.tipoDeCampo")] : []);
    }

    [Fact]
    public async Task Handle_CampoRecusadoDepoisDeGrupoDescartado_ApontaIndiceDoModelo()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Processo.DefinirItens([DadoBooleanoJaColetado("DECLARA_IRPF_MEMBRO_FAMILIA", "IRPF")]).IsSuccess.Should().BeTrue();
        GrupoColetadoInput descartado = Composicao(Campo("SOB_GUARDA_MEMBRO_FAMILIA", 0));
        DadoColetadoInput campo = EntradaDoDadoColetadoDeTeste.Coletando("DECLARA_IRPF_MEMBRO_FAMILIA", 0).DoTipo("INVALIDO").Construir();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao,
            Modelo(PapelDoFormularioDeTeste.Habilitacao, [], grupos: [descartado, Composicao(campo)]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            ("ItemFormulario.TipoDeCampoInvalido", "modelo.grupos[1].subitens[0].apresentacao.tipoDeCampo"),
            ("DadoColetado.DadoDuplicado", "modelo.grupos[1].subitens[0].dadoCodigo"));
    }
    [Fact]
    public async Task Handle_GrupoRecusadoComCodigoDeOutroFormulario_AcumulaRecusas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Processo.DefinirItens([DadoBooleanoJaColetado("CERTIFICADO", "Certificado")]).IsSuccess.Should().BeTrue();
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with { Codigo = "CERTIFICADO", Ocorrencias = null };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao,
            Modelo(PapelDoFormularioDeTeste.Habilitacao, [], grupos: [grupo]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            ("GrupoFormulario.OcorrenciasObrigatorias", "modelo.grupos[0].ocorrencias.minimo"),
            ("GrupoFormulario.OcorrenciasObrigatorias", "modelo.grupos[0].ocorrencias.incluiCandidato"),
            ("DadoColetado.DadoDuplicado", "modelo.grupos[0].codigo"),
            ("GrafoFormulario.DadoDuplicado", null));
    }
    [Fact]
    public async Task Handle_CampoRecusadoComCodigoDeOutroFormulario_AcumulaRecusas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Processo.DefinirItens([DadoBooleanoJaColetado("DECLARA_IRPF_MEMBRO_FAMILIA", "IRPF")]).IsSuccess.Should().BeTrue();
        DadoColetadoInput campo = EntradaDoDadoColetadoDeTeste.Coletando("DECLARA_IRPF_MEMBRO_FAMILIA", 0).DoTipo("INVALIDO").Construir();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao,
            Modelo(PapelDoFormularioDeTeste.Habilitacao, [], grupos: [Composicao(campo)]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            ("ItemFormulario.TipoDeCampoInvalido", "modelo.grupos[0].subitens[0].apresentacao.tipoDeCampo"),
            ("DadoColetado.DadoDuplicado", "modelo.grupos[0].subitens[0].dadoCodigo"));
    }

    [Fact]
    public async Task Handle_ItemRecusadoComCodigoDeCalculo_AcumulaRecusas()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        ConfiguracaoDerivacaoDado calculo = ConfiguracaoDerivacaoDado.Criar("COR_RACA", [RegraDerivacaoConfigurada.Criar(0, null, []).Value!]).Value!;
        cenario.Processo.DefinirRegrasDerivacao([calculo]).IsSuccess.Should().BeTrue();
        DadoColetadoInput item = Montar("COR_RACA", 0).DoTipo("INVALIDO").Construir();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao,
            Modelo(PapelDoFormularioDeTeste.Habilitacao, [item]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            ("ItemFormulario.TipoDeCampoInvalido", "modelo.itens[0].apresentacao.tipoDeCampo"),
            ("ConfiguracaoDerivacaoDado.CodigoDadoDuplicado", "modelo.itens"));
    }

    [Fact]
    public async Task Handle_GrupoAceitoComCodigoDeOutroFormulario_NaoRepeteRecusa()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Processo.DefinirItens([DadoBooleanoJaColetado("CERTIFICADO", "Certificado")]).IsSuccess.Should().BeTrue();
        GrupoColetadoInput grupo = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with { Codigo = "CERTIFICADO" };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao,
            Modelo(PapelDoFormularioDeTeste.Habilitacao, [], grupos: [grupo]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            ("DadoColetado.DadoDuplicado", "modelo.grupos[0].codigo"),
            ("GrafoFormulario.DadoDuplicado", null));
    }

    [Fact]
    public async Task Handle_GrupoDescartadoComCodigoDeOutroFormulario_NaoConfereCodigo()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Processo.DefinirItens([DadoBooleanoJaColetado("CERTIFICADO", "Certificado")]).IsSuccess.Should().BeTrue();
        GrupoColetadoInput grupo = Composicao(Campo("SOB_GUARDA_MEMBRO_FAMILIA", 0)) with { Codigo = "CERTIFICADO", Ocorrencias = null };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao,
            Modelo(PapelDoFormularioDeTeste.Habilitacao, [], grupos: [grupo]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().BeEmpty();
        resultado.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_ItemRecusadoComCodigoRepetido_ApontaPosicaoERepeticao()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        DadoColetadoInput aceito = Item("QUILOMBOLA", 0);
        DadoColetadoInput recusado = Montar("QUILOMBOLA", 1).DoTipo("INVALIDO").Construir();
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao,
            Modelo(PapelDoFormularioDeTeste.Habilitacao, [aceito, recusado]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            ("ItemFormulario.TipoDeCampoInvalido", "modelo.itens[1].apresentacao.tipoDeCampo"),
            ("GrafoFormulario.DadoDuplicado", null));
    }

    [Fact]
    public async Task Handle_GrupoRecusadoDepoisDeDescartado_UsaIndiceDoModelo()
    {
        CenarioDaAplicacaoDoModeloDeFormulario cenario = new();
        cenario.Processo.DefinirItens([DadoBooleanoJaColetado("CERTIFICADO", "Certificado")]).IsSuccess.Should().BeTrue();
        GrupoColetadoInput descartado = Composicao(Campo("SOB_GUARDA_MEMBRO_FAMILIA", 0)) with { Codigo = "DESCARTADO" };
        GrupoColetadoInput recusado = Composicao(Campo("DECLARA_IRPF_MEMBRO_FAMILIA", 0)) with { Codigo = "CERTIFICADO", Ocorrencias = null };
        Result<AplicacaoDeModeloDto> resultado = await cenario.AplicarAsync(PapelDoFormularioDeTeste.Habilitacao,
            Modelo(PapelDoFormularioDeTeste.Habilitacao, [], grupos: [descartado, recusado]));
        resultado.Errors.Select(static e => (e.Error.Code, e.Field)).Should().Equal(
            ("GrupoFormulario.OcorrenciasObrigatorias", "modelo.grupos[1].ocorrencias.minimo"),
            ("GrupoFormulario.OcorrenciasObrigatorias", "modelo.grupos[1].ocorrencias.incluiCandidato"),
            ("DadoColetado.DadoDuplicado", "modelo.grupos[1].codigo"),
            ("GrafoFormulario.DadoDuplicado", null));
    }

}
