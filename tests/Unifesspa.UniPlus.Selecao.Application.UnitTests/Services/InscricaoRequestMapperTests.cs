namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;


using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Testes.Compartilhado;

/// <summary>
/// A anotação de nulidade não alcança os elementos de uma coleção genérica: o corpo com a lista de um
/// grupo nula, ou com uma ocorrência nula, desserializa sem erro e tem de ser recusado na leitura.
/// </summary>
public sealed class InscricaoRequestMapperTests
{
    [Fact(DisplayName = "ParaGrupos recusa a lista de grupo nula no caminho do grupo")]
    public void ParaGrupos_ListaNula_RecusaNoCaminhoDoGrupo()
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> grupos = new(StringComparer.Ordinal)
        {
            ["DEPENDENTES"] = null!,
        };

        Result<Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>> resultado = InscricaoRequestMapper.ParaGrupos(grupos);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("DEPENDENTES");
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.GrupoMalFormado);
        resultado.Error.Message.Should().NotContain("DEPENDENTES");
    }

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> GruposComOcorrenciaENulos() => new(StringComparer.Ordinal)
    {
        ["DEPENDENTES"] =
        [
            new OcorrenciaDeGrupoInscricaoInput("a", null),
            null!,
        ],
        ["OUTRO"] = null!,
    };

    [Fact(DisplayName = "ParaGrupos recusa a ocorrência nula no caminho da ocorrência e segue lendo as demais")]
    public void ParaGrupos_OcorrenciaNula_RecusaNoCaminhoDaOcorrencia()
    {
        Result<Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>> resultado = InscricaoRequestMapper.ParaGrupos(GruposComOcorrenciaENulos());

        resultado.Errors.Select(static e => e.Field).Should().BeEquivalentTo("DEPENDENTES[1]", "OUTRO");
        resultado.Errors.Should().OnlyContain(static e => e.Error.Code == InscricaoErrorCodes.GrupoMalFormado);
        resultado.Errors.Select(static e => e.Error.Message).Should()
            .NotContain(static mensagem => mensagem.Contains("DEPENDENTES", StringComparison.Ordinal) || mensagem.Contains("OUTRO", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "ParaGrupos lê o grupo bem formado, com a ocorrência sem respostas valendo vazia")]
    public void ParaGrupos_GrupoBemFormado_Le()
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> grupos = new(StringComparer.Ordinal)
        {
            ["DEPENDENTES"] = [new OcorrenciaDeGrupoInscricaoInput("a", null)],
        };

        Result<Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>> resultado = InscricaoRequestMapper.ParaGrupos(grupos);

        resultado.IsSuccess.Should().BeTrue();
        OcorrenciaDeGrupoInscricao ocorrencia = resultado.Value!["DEPENDENTES"].Should().ContainSingle().Subject;
        ocorrencia.Id.Should().Be("a");
        ocorrencia.Respostas.Should().BeEmpty();
    }

    [Fact(DisplayName = "ParaAceites recusa o aceite nulo no caminho do aceite e segue lendo os demais")]
    public void ParaAceites_AceiteNulo_RecusaNoCaminhoDoAceite()
    {
        Result<List<AceiteDeTermo>> resultado = InscricaoRequestMapper.ParaAceites(
        [
            new AceiteDeTermoInput(FormularioDeTeste.CodigoDaInscricao, "LGPD", Guid.NewGuid(), "hash"),
            null!,
        ]);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("aceites[1]");
        resultado.Error!.Code.Should().Be(InscricaoErrorCodes.AceiteMalFormado);
    }

    [Fact(DisplayName = "ParaAceites recusa o aceite sem o código do formulário, sem o código do termo ou sem hash no caminho do campo, porque a gravação exige os três")]
    public void ParaAceites_AceiteSemFormularioCodigoOuSemHash_RecusaNoCaminhoDoCampo()
    {
        Result<List<AceiteDeTermo>> resultado = InscricaoRequestMapper.ParaAceites(
        [
            new AceiteDeTermoInput(null!, "LGPD", Guid.NewGuid(), "hash"),
            new AceiteDeTermoInput(FormularioDeTeste.CodigoDaInscricao, null!, Guid.NewGuid(), "hash"),
            new AceiteDeTermoInput(FormularioDeTeste.CodigoDaInscricao, "LGPD", Guid.NewGuid(), null!),
        ]);

        resultado.Errors.Select(static e => e.Field).Should().BeEquivalentTo("aceites[0].formularioCodigo", "aceites[1].codigo", "aceites[2].hashVersao");
        resultado.Errors.Should().OnlyContain(static e => e.Error.Code == InscricaoErrorCodes.AceiteMalFormado);
    }

    [Fact(DisplayName = "ParaAceites recusa o aceite sem a versão como campo obrigatório, junto das demais ausências do mesmo aceite")]
    public void ParaAceites_AceiteSemVersao_RecusaComoObrigatorio()
    {
        Result<List<AceiteDeTermo>> resultado = InscricaoRequestMapper.ParaAceites(
        [
            new AceiteDeTermoInput(FormularioDeTeste.CodigoDaInscricao, "LGPD", null, "hash"),
            new AceiteDeTermoInput(FormularioDeTeste.CodigoDaInscricao, null!, null, "hash"),
        ]);

        resultado.Errors.Select(static e => (e.Field, e.Error.Code)).Should().Equal(
            ("aceites[0].versaoId", CodigosDeValidacao.Obrigatorio),
            ("aceites[1].codigo", InscricaoErrorCodes.AceiteMalFormado),
            ("aceites[1].versaoId", CodigosDeValidacao.Obrigatorio));
    }

    [Fact(DisplayName = "ParaAceites lê o aceite bem formado e trata a lista ausente como vazia")]
    public void ParaAceites_AceiteBemFormado_Le()
    {
        Guid versao = Guid.NewGuid();

        Result<List<AceiteDeTermo>> lido = InscricaoRequestMapper.ParaAceites([new AceiteDeTermoInput(FormularioDeTeste.CodigoDaInscricao, "LGPD", versao, "hash")]);
        Result<List<AceiteDeTermo>> ausente = InscricaoRequestMapper.ParaAceites(null);

        lido.Value.Should().ContainSingle().Which.Should().Be(new AceiteDeTermo(FormularioDeTeste.CodigoDaInscricao, "LGPD", versao, "hash"));
        ausente.Value.Should().BeEmpty();
    }

    [Theory(DisplayName = "ParaGrupos recusa a ocorrência sem id, nulo, vazio ou em branco, no campo do id, sem repetir o código do grupo")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ParaGrupos_OcorrenciaSemId_RecusaNoCampoDoId(string? id)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> grupos = new(StringComparer.Ordinal)
        {
            ["DEPENDENTES"] = [new OcorrenciaDeGrupoInscricaoInput("a", null), new OcorrenciaDeGrupoInscricaoInput(id, null)],
        };

        Result<Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>> resultado = InscricaoRequestMapper.ParaGrupos(grupos);

        resultado.Errors.Should().ContainSingle().Which.Field.Should().Be("DEPENDENTES[1].id");
        resultado.Error!.Code.Should().Be(CodigosDeValidacao.Obrigatorio);
        resultado.Error.Message.Should().NotContain("DEPENDENTES");
    }

    [Fact(DisplayName = "ParaGrupos recusa o id ausente junto da ocorrência nula e da lista nula, na mesma resposta")]
    public void ParaGrupos_IdAusenteEOutrasRecusas_Acumula()
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> grupos = new(StringComparer.Ordinal)
        {
            ["DEPENDENTES"] = [new OcorrenciaDeGrupoInscricaoInput(null, null), null!, new OcorrenciaDeGrupoInscricaoInput(null, null)],
            ["OUTRO"] = null!,
        };

        Result<Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>> resultado = InscricaoRequestMapper.ParaGrupos(grupos);

        resultado.Errors.Select(static e => e.Field).Should().Equal("DEPENDENTES[0].id", "DEPENDENTES[1]", "DEPENDENTES[2].id", "OUTRO");
    }

    [Fact(DisplayName = "O corpo da inscrição soma a recusa dos grupos e a dos aceites na mesma resposta, no rascunho e no envio")]
    public void Corpo_GrupoEAceiteRecusados_SomaAsRecusas()
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> grupos = new(StringComparer.Ordinal)
        {
            ["DEPENDENTES"] = [new OcorrenciaDeGrupoInscricaoInput(null, null)],
        };
        InscricaoRequest request = new(null, null, grupos, [new AceiteDeTermoInput(null, "LGPD", Guid.NewGuid(), null)]);

        Result<CorpoDoRascunho> rascunho = CorpoDoRascunho.De(request);
        Result<CorpoDoEnvio> envio = CorpoDoEnvio.De(request);

        string[] esperado = ["DEPENDENTES[0].id", "aceites[0].formularioCodigo", "aceites[0].hashVersao"];
        rascunho.Errors.Select(static e => e.Field).Should().Equal(esperado);
        envio.Errors.Select(static e => e.Field).Should().Equal(esperado);
    }
}
