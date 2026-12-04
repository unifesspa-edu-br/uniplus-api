namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

public sealed class AceiteNoUsoTests
{
    [Fact]
    public void AceitarNoUso_SemVersaoVigente_RecusaAntesDasDemaisCondicoes()
    {
        Result<AceiteDoTermoDeConfidencialidade> resultado = TermoDeConfidencialidade.RegistroInicial()
            .AceitarNoUso(null, Guid.NewGuid(), TermosDeTeste.Autor, [], TermosDeTeste.PublicadoEm);
        resultado.Error!.Code.Should().Be(TermoErrorCodes.SemVersaoVigente);
    }

    [Fact]
    public void AceitarNoUso_VersaoDiferenteSemPendencias_RecusaSemAceitePendente()
    {
        (TermoDeConfidencialidade termo, VersaoDoTermoDeConfidencialidade vigente) = Publicar();
        Result<AceiteDoTermoDeConfidencialidade> resultado = termo.AceitarNoUso(vigente, Guid.NewGuid(), TermosDeTeste.Autor, [], TermosDeTeste.PublicadoEm);
        resultado.Error!.Code.Should().Be(TermoErrorCodes.SemAceitePendente);
    }

    [Fact]
    public void AceitarNoUso_VersaoDiferenteComPendencias_RecusaVigenteAlterado()
    {
        (TermoDeConfidencialidade termo, VersaoDoTermoDeConfidencialidade vigente) = Publicar();
        Result<AceiteDoTermoDeConfidencialidade> resultado = termo.AceitarNoUso(vigente, Guid.NewGuid(), TermosDeTeste.Autor, [Guid.NewGuid()], TermosDeTeste.PublicadoEm);
        resultado.Error!.Code.Should().Be(TermoErrorCodes.VigenteAlterado);
        resultado.Error.Message.Should().Be("Outra versão do termo foi publicada depois que a tela foi aberta. Leia a versão nova e aceite de novo.");
    }

    [Fact]
    public void AceitarNoUso_SemConcessoesPendentes_Recusa()
    {
        (TermoDeConfidencialidade termo, VersaoDoTermoDeConfidencialidade vigente) = Publicar();
        Result<AceiteDoTermoDeConfidencialidade> resultado = termo.AceitarNoUso(vigente, vigente.Id, TermosDeTeste.Autor, [], TermosDeTeste.PublicadoEm);
        resultado.Error!.Code.Should().Be(TermoErrorCodes.SemAceitePendente);
        resultado.Error.Message.Should().Be("Você já aceitou a versão exigida do Termo de Confidencialidade e Responsabilidade, ou não tem perfil que o exija. Nada foi registrado.");
    }

    [Fact]
    public void AceitarNoUso_ComPendencias_RegistraPessoaVersaoEConcessoesImutaveis()
    {
        (TermoDeConfidencialidade termo, VersaoDoTermoDeConfidencialidade vigente) = Publicar();
        Guid[] concessoes = [Guid.NewGuid(), Guid.NewGuid()];
        Guid primeira = concessoes[0];
        AceiteDoTermoDeConfidencialidade aceite = termo.AceitarNoUso(vigente, vigente.Id, TermosDeTeste.Autor, concessoes, TermosDeTeste.PublicadoEm).Value!;
        concessoes[0] = Guid.NewGuid();
        aceite.PedidoId.Should().BeNull();
        aceite.Pessoa.Should().Be(TermosDeTeste.Autor);
        aceite.VersaoDoTermoDeConfidencialidadeId.Should().Be(vigente.Id);
        aceite.Numero.Should().Be(vigente.Numero);
        aceite.Resumo.Should().Be(vigente.Resumo);
        aceite.AceitoEm.Should().Be(TermosDeTeste.PublicadoEm);
        aceite.ConcessoesCobertas.Should().Equal(primeira, concessoes[1]);
    }

    [Fact]
    public void RegistrarNoUso_SemConcessoes_Recusa()
    {
        Action registrar = () => AceiteDoTermoDeConfidencialidade.RegistrarNoUso(TermosDeTeste.Publicada(), TermosDeTeste.Autor, [], TermosDeTeste.PublicadoEm);
        registrar.Should().Throw<ArgumentException>();
    }

    private static (TermoDeConfidencialidade, VersaoDoTermoDeConfidencialidade) Publicar()
    {
        TermoDeConfidencialidade termo = TermoDeConfidencialidade.RegistroInicial();
        return (termo, termo.Publicar(TermosDeTeste.Conteudo(), TermosDeTeste.Autor, null, null, TermosDeTeste.PublicadoEm).Value!);
    }
}
