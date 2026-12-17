namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authorization;

using System.Text;
using System.Text.Json.Nodes;

using Avro;
using Avro.Generic;
using Avro.IO;
using Avro.Specific;

using AwesomeAssertions;

using unifesspa.uniplus.autorizacao.registrodeacesso;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Enums;
using Unifesspa.UniPlus.Infrastructure.Core.Authorization.Avro;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Authorization.RegistroDeAcessoDeTeste;

/// <summary>
/// O campo opcional da consulta de conta no valor Avro do registro de acesso: ida e volta, leitura de registro gravado antes
/// do campo e ausência de qualquer dado da pessoa procurada.
/// </summary>
public sealed class ConsultaDeContaNoRegistroAvroTests
{
    private const string CpfFicticio = "52998224725";
    private const string CpfFicticioFormatado = "529.982.247-25";

    [Fact(DisplayName = "A entrada de início volta da ida e volta com o momento INICIO e sem situação")]
    public void Inicio_VoltaSemSituacao()
    {
        RegistroDecisaoAcesso origem = Registro(resourceId: Guid.CreateVersion7()).ComConsultaDeConta(ConsultaDeContaRegistrada.Inicio());

        ConsultaDeContaDoRegistro lida = IdaEVolta(MapeadorDoRegistroDeAcesso.ParaLote([origem])).Registros[0].Registro.ConsultaDeConta!;

        (lida.Momento, lida.Situacao, lida.BancaSolicitadaId).Should().Be(("INICIO", (string?)null, (string?)null));
    }

    [Theory(DisplayName = "A entrada final volta da ida e volta com o código estável da situação")]
    [InlineData(SituacaoDaBuscaDeConta.Encontrada, "ENCONTRADA")]
    [InlineData(SituacaoDaBuscaDeConta.SemContaDisponivel, "SEM_CONTA_DISPONIVEL")]
    [InlineData(SituacaoDaBuscaDeConta.BuscaNaoExecutada, "BUSCA_NAO_EXECUTADA")]
    [InlineData(SituacaoDaBuscaDeConta.FalhaNaBusca, "FALHA_NA_BUSCA")]
    public void Final_VoltaComOCodigoDaSituacao(SituacaoDaBuscaDeConta situacao, string codigo)
    {
        RegistroDecisaoAcesso origem = Registro(resourceId: Guid.CreateVersion7()).ComConsultaDeConta(ConsultaDeContaRegistrada.Final(situacao));

        EntradaDoLote lida = IdaEVolta(MapeadorDoRegistroDeAcesso.ParaLote([origem])).Registros[0];

        (lida.Registro.ConsultaDeConta!.Momento, lida.Registro.ConsultaDeConta.Situacao).Should().Be(("FINAL", codigo));
        lida.Registro.Resultado.Should().Be("permitido", "o resultado continua sendo a decisão de acesso");
        lida.Chave.Should().Be(origem.Chave);
    }

    [Fact(DisplayName = "Sem banca resolvida, o recurso fica ausente e a banca solicitada é gravada à parte")]
    public void SemBancaResolvida_BancaSolicitadaVaiAParte()
    {
        Guid solicitada = Guid.CreateVersion7();
        RegistroDecisaoAcesso origem = Registro(resultado: ResultadoDoAcesso.Negado)
            .ComConsultaDeConta(ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.BuscaNaoExecutada, solicitada));

        RegistroDeAcesso lido = IdaEVolta(MapeadorDoRegistroDeAcesso.ParaLote([origem])).Registros[0].Registro;

        lido.ResourceId.Should().BeNull();
        lido.ConsultaDeConta!.BancaSolicitadaId.Should().Be(solicitada.ToString("D"));
        lido.Resultado.Should().Be("negado");
    }

    [Fact(DisplayName = "O registro de outro acesso grava o campo como nulo")]
    public void OutroAcesso_CampoNulo() =>
        IdaEVolta(MapeadorDoRegistroDeAcesso.ParaLote([Registro()])).Registros[0].Registro.ConsultaDeConta.Should().BeNull();

    [Fact(DisplayName = "O registro gravado antes do campo é lido pelo esquema novo, com a consulta ausente")]
    public void RegistroAntigo_LidoPeloEsquemaNovo()
    {
        RegistroDecisaoAcesso origem = Registro(resourceId: Guid.CreateVersion7());
        RecordSchema esquemaAntigo = EsquemaSemOCampo();

        LoteDoRegistroDeAcesso lido = LerComEsquemaNovo(EscreverComEsquemaAntigo(esquemaAntigo, MapeadorDoRegistroDeAcesso.ParaLote([origem])), esquemaAntigo);

        lido.Registros.Should().ContainSingle();
        lido.Registros[0].Registro.ConsultaDeConta.Should().BeNull();
        lido.Registros[0].Registro.Permissao.Should().Be(origem.Permissao);
        lido.Registros[0].Chave.Should().Be(origem.Chave);
    }

    [Fact(DisplayName = "O esquema novo só acrescentou um campo opcional com valor padrão nulo")]
    public void EsquemaNovo_AcrescentouSoUmCampoOpcionalComPadraoNulo()
    {
        Field campo = EsquemaDoRegistroDeAcesso.Registro.Fields.Single(static f => f.Name == "consultaDeConta");

        EsquemaDoRegistroDeAcesso.Registro.Fields.Count.Should().Be(EsquemaDoRegistro(EsquemaSemOCampo()).Fields.Count + 1);
        campo.Schema.Tag.Should().Be(Schema.Type.Union);
        campo.DefaultValue!.Type.ToString().Should().Be("Null");
    }

    [Fact(DisplayName = "O registro da consulta só tem os campos momento, situação e banca solicitada: nenhum dado da pessoa procurada")]
    public void ConsultaDeConta_SoTemOsCamposPermitidos()
    {
        EsquemaDoRegistroDeAcesso.ConsultaDeConta.Fields.Select(static f => f.Name).Should().Equal("momento", "situacao", "bancaSolicitadaId");
        EsquemaDoRegistroDeAcesso.Registro.Fields.Select(static f => f.Name).Should()
            .NotContain(static nome => nome.Contains("cpf", StringComparison.OrdinalIgnoreCase)
                || nome.Contains("indice", StringComparison.OrdinalIgnoreCase)
                || nome.Contains("nome", StringComparison.OrdinalIgnoreCase)
                || nome.Contains("procurada", StringComparison.OrdinalIgnoreCase));
    }

    [Theory(DisplayName = "Os bytes das entradas da consulta não contêm o CPF consultado, nem formatado")]
    [InlineData(false)]
    [InlineData(true)]
    public void Bytes_NaoContemOCpf(bool permitido)
    {
        ResultadoDoAcesso resultado = permitido ? ResultadoDoAcesso.Permitido : ResultadoDoAcesso.Negado;
        RegistroDecisaoAcesso registro = Registro(resultado: resultado, requestId: "req-consulta");
        RegistroDecisaoAcesso[] entradas = permitido
            ? [registro.ComConsultaDeConta(ConsultaDeContaRegistrada.Inicio()), registro.ComConsultaDeConta(ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.Encontrada))]
            : [registro.ComConsultaDeConta(ConsultaDeContaRegistrada.Final(SituacaoDaBuscaDeConta.BuscaNaoExecutada, Guid.CreateVersion7()))];

        byte[] bytes = Escrever(MapeadorDoRegistroDeAcesso.ParaLote(entradas));

        Contem(bytes, CpfFicticio).Should().BeFalse();
        Contem(bytes, CpfFicticioFormatado).Should().BeFalse();
    }

    private static bool Contem(byte[] bytes, string texto) => bytes.AsSpan().IndexOf(Encoding.UTF8.GetBytes(texto)) >= 0;

    private static RecordSchema EsquemaSemOCampo()
    {
        using StreamReader leitor = new(
            EsquemaDoRegistroDeAcesso.AssemblyDoRecurso.GetManifestResourceStream(EsquemaDoRegistroDeAcesso.NomeDoRecurso)!);
        JsonNode raiz = JsonNode.Parse(leitor.ReadToEnd())!;
        JsonArray campos = raiz["fields"]![0]!["type"]!["items"]!["fields"]![1]!["type"]!["fields"]!.AsArray();
        campos.Remove(campos.Single(static campo => campo!["name"]!.GetValue<string>() == "consultaDeConta"));

        return (RecordSchema)Schema.Parse(raiz.ToJsonString());
    }

    private static RecordSchema EsquemaDaEntrada(RecordSchema lote) => (RecordSchema)((ArraySchema)lote.Fields[0].Schema).ItemSchema;

    private static RecordSchema EsquemaDoRegistro(RecordSchema lote) => (RecordSchema)EsquemaDaEntrada(lote).Fields[1].Schema;

    private static byte[] EscreverComEsquemaAntigo(RecordSchema esquemaAntigo, LoteDoRegistroDeAcesso lote)
    {
        RecordSchema entradaAntiga = EsquemaDaEntrada(esquemaAntigo);
        RecordSchema registroAntigo = EsquemaDoRegistro(esquemaAntigo);
        GenericRecord raiz = new(esquemaAntigo);
        raiz.Add("registros", lote.Registros.Select(entrada => EntradaAntiga(entradaAntiga, registroAntigo, entrada)).ToArray());

        using MemoryStream fluxo = new();
        new GenericDatumWriter<GenericRecord>(esquemaAntigo).Write(raiz, new BinaryEncoder(fluxo));

        return fluxo.ToArray();
    }

    private static GenericRecord EntradaAntiga(RecordSchema entradaAntiga, RecordSchema registroAntigo, EntradaDoLote entrada)
    {
        GenericRecord registro = new(registroAntigo);
        foreach (Field campo in registroAntigo.Fields)
        {
            registro.Add(campo.Name, entrada.Registro.Get(campo.Pos));
        }

        GenericRecord resultado = new(entradaAntiga);
        resultado.Add("chave", entrada.Chave);
        resultado.Add("registro", registro);

        return resultado;
    }

    private static LoteDoRegistroDeAcesso LerComEsquemaNovo(byte[] bytes, RecordSchema esquemaAntigo)
    {
        using MemoryStream fluxo = new(bytes);

        return new SpecificDatumReader<LoteDoRegistroDeAcesso>(esquemaAntigo, EsquemaDoRegistroDeAcesso.Lote)
            .Read(null!, new BinaryDecoder(fluxo));
    }

    private static byte[] Escrever(LoteDoRegistroDeAcesso lote)
    {
        using MemoryStream fluxo = new();
        new SpecificDatumWriter<LoteDoRegistroDeAcesso>(EsquemaDoRegistroDeAcesso.Lote).Write(lote, new BinaryEncoder(fluxo));

        return fluxo.ToArray();
    }

    private static LoteDoRegistroDeAcesso IdaEVolta(LoteDoRegistroDeAcesso lote)
    {
        using MemoryStream fluxo = new(Escrever(lote));

        return new SpecificDatumReader<LoteDoRegistroDeAcesso>(EsquemaDoRegistroDeAcesso.Lote, EsquemaDoRegistroDeAcesso.Lote)
            .Read(null!, new BinaryDecoder(fluxo));
    }
}
