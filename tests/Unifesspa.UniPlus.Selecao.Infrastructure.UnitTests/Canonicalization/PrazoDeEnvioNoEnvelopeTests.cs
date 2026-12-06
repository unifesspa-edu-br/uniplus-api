namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Canonicalization;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Conferencias;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class PrazoDeEnvioNoEnvelopeTests
{
    [Fact]
    public void LerFormularios_PrazoDeclarado_ConservaPrazoEHash()
    {
        JsonObject documento = Documento();
        LeitorEnvelope leitor = new();
        (IReadOnlyList<FormularioProcesso> formularios, _) = LeituraDosFormularios.LerFormularios(leitor, documento, FormulariosDoDocumentoDeTeste.SemFases);
        leitor.Falhou.Should().BeFalse();
        formularios.Single().PrazoDeEnvio!.Inicio.Should().Be(DateTimeOffset.Parse("2026-03-01T00:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
        PerfilCanonicoV1 perfil = PerfilCanonicoV1.Instancia;
        JsonObject copia = JsonNode.Parse(perfil.Serializar(documento))!.AsObject();
        perfil.HashHex(perfil.Serializar(copia)).Should().Be(perfil.HashHex(perfil.Serializar(documento)));
    }

    [Fact]
    public void LerESerializar_EnvelopeComFormularioReconstruido_PreservaHash()
    {
        EntradaCanonicalizacao entrada = EntradaComPrazo();
        SnapshotPublicacaoCanonicalizer canonicalizador = new();
        SnapshotCanonico original = canonicalizador.Canonicalizar(entrada);
        DocumentoCongelado congelado = new(original.Bytes, original.SchemaVersion, original.AlgoritmoHash, entrada.HashDocumento);
        VersaoConfiguracao versao = VersaoConfiguracao.Abrir(entrada.Processo.Id, congelado, Guid.NewGuid(), "usuario-ficticio", DateTimeOffset.UnixEpoch);
        Result<EnvelopeReidratado> lido = new EnvelopeCodec().Reidratar(versao);
        lido.IsSuccess.Should().BeTrue(lido.Error?.Message);
        FormularioProcesso formulario = lido.Value!.Configuracao.Coleta.Formularios.Single();
        formulario.PrazoDeEnvio!.Inicio.Should().Be(new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero));
        entrada.Processo.DefinirFormulario(formulario.Declarado, formulario.Titulo, formulario.Paginas, null, new(formulario.ConsequenciaDaFaltaDeEnvio, formulario.PrazoDeEnvio), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (formulario.Paginas).Select(static pagina => pagina.Codigo)])).IsSuccess.Should().BeTrue();
        SnapshotCanonico recodificado = canonicalizador.Canonicalizar(entrada);
        PerfilCanonicoV1.Instancia.HashHex(recodificado.Bytes).Should().Be(PerfilCanonicoV1.Instancia.HashHex(original.Bytes));
    }

    private static EntradaCanonicalizacao EntradaComPrazo()
    {
        EntradaCanonicalizacao entrada = ExemploDeConfiguracao.Entrada();
        TipoDeAtoCongelado ato = new("RESULTADO_CLASSIFICACAO", "Resultado da classificação", true, true, false);
        entrada = entrada with { DadosDeCatalogo = new(TiposDeAtoCongelados: new Dictionary<string, TipoDeAtoCongelado> { [ato.Codigo] = ato }) };
        entrada.Processo.DefinirTaxaInscricao(ConfiguracaoTaxaInscricao.Criar(false, null, null).Value!).IsSuccess.Should().BeTrue();
        LeitorEnvelope leitor = new();
        (IReadOnlyList<FormularioProcesso> formularios, _) = LeituraDosFormularios.LerFormularios(leitor, Documento(), FormulariosDoDocumentoDeTeste.SemFases);
        leitor.Falhou.Should().BeFalse();
        FormularioProcesso formulario = formularios.Single();
        entrada.Processo.DefinirFormulario(formulario.Declarado, formulario.Titulo, formulario.Paginas, null, new(null, formulario.PrazoDeEnvio), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (formulario.Paginas).Select(static pagina => pagina.Codigo)])).IsSuccess.Should().BeTrue();
        return entrada;
    }

    [Fact]
    public void SerializarFormularios_PrazoDeclarado_GravaDeclaradoEResolvido()
    {
        ProcessoSeletivo processo = ExemploDeConfiguracao.Entrada().Processo;
        PaginaDoFormulario[] paginas = [
            PaginaDoFormulario.Criar(new PaginaEstrutura("DADOS", 0, TipoPaginaFormulario.Secao, null), "Dados", null, null).Value!,
            PaginaDoFormulario.Criar(new PaginaEstrutura("REVISAO", 1, TipoPaginaFormulario.Bloco, BlocoSistema.RevisaoEAceite), "Revisão", null, null).Value!,
        ];
        processo.DefinirFormulario(new FormularioDeclarado(CodigoDoFormulario.Criar("HABILITACAO").Value!, null, true), null, paginas, itensDaCriacao: null, new(null, null), Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados.CatalogoDosDadosCitados.Vazio, Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta.PosicoesEnviadas.DasPaginasEnviadas([.. (paginas).Select(static pagina => pagina.Codigo)])).IsSuccess.Should().BeTrue();
        FormularioProcesso formulario = processo.Formularios[0];
        DateTimeOffset inicio = new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
        formulario.DeclararPrazoDeEnvio(new(inicio, null));
        JsonObject escrito = SerializacaoDosFormularios.SerializarFormularios(processo).OfType<JsonObject>()
            .Single(f => f["codigo"]!.GetValue<string>() == formulario.Codigo.Valor);
        escrito["inicioDoEnvio"]!.GetValue<string>().Should().Be("2026-03-01T00:00:00.000000Z");
        escrito["prazoDeEnvio"]!["inicio"]!.GetValue<string>().Should().Be("2026-03-01T00:00:00.000000Z");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LerFormularios_PrazoAdulteradoOuAusente_Recusa(bool remover)
    {
        JsonObject documento = Documento();
        JsonObject formulario = documento["formularios"]![0]!.AsObject();
        if (remover)
            formulario.Remove("prazoDeEnvio");
        else
            formulario["prazoDeEnvio"]!["inicio"] = "2026-03-02T00:00:00.000000Z";
        LeitorEnvelope leitor = new();
        LeituraDosFormularios.LerFormularios(leitor, documento, FormulariosDoDocumentoDeTeste.SemFases);
        leitor.Falhou.Should().BeTrue();
    }

    private static JsonObject Documento()
    {
        JsonObject formulario = FormularioComTermosNoEnvelope.Formulario("INSCRICAO");
        formulario["inicioDoEnvio"] = "2026-03-01T00:00:00.000000Z";
        formulario["prazoDeEnvio"]!["inicio"] = "2026-03-01T00:00:00.000000Z";
        return FormularioComTermosNoEnvelope.Documento(formulario);
    }
}
