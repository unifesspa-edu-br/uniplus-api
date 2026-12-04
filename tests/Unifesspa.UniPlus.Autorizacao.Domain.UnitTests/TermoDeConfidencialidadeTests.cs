namespace Unifesspa.UniPlus.Autorizacao.Domain.UnitTests;

using AwesomeAssertions;

using Unifesspa.UniPlus.Autorizacao.Application.TextoFormatado;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>A publicação das versões do termo e a vigência.</summary>
public sealed class TermoDeConfidencialidadeTests
{
    [Fact(DisplayName = "A primeira publicação, sem vigente esperada, vira a versão 1 e a vigente, com o autor gravado")]
    public void Publicar_Primeira_VersaoUm()
    {
        TermoDeConfidencialidade termo = TermoDeConfidencialidade.RegistroInicial();

        VersaoDoTermoDeConfidencialidade versao = termo.Publicar(TermosDeTeste.Conteudo(), TermosDeTeste.Autor, null, null, TermosDeTeste.PublicadoEm).Value!;

        versao.Numero.Should().Be(1);
        termo.VersaoVigenteId.Should().Be(versao.Id);
        termo.UltimoNumero.Should().Be(1);
        termo.NumeroDaVersaoExigida.Should().Be(1);
        versao.ExigeNovoAceite.Should().BeTrue();
        versao.AutorContaId.Should().Be("diogo.souza");
        versao.Resumo.Should().Be(TermosDeTeste.Conteudo().Resumo);
    }

    [Fact(DisplayName = "A segunda publicação com a vigente certa vira a versão 2 e a nova vigente")]
    public void Publicar_Segunda_VersaoDois()
    {
        TermoDeConfidencialidade termo = TermoDeConfidencialidade.RegistroInicial();
        VersaoDoTermoDeConfidencialidade primeira = termo.Publicar(TermosDeTeste.Conteudo(), TermosDeTeste.Autor, null, null, TermosDeTeste.PublicadoEm).Value!;

        VersaoDoTermoDeConfidencialidade segunda = termo.Publicar(TermosDeTeste.Conteudo("segunda"), TermosDeTeste.Autor, primeira, primeira.Id, TermosDeTeste.PublicadoEm).Value!;

        segunda.Numero.Should().Be(2);
        termo.NumeroDaVersaoExigida.Should().Be(2);
        termo.VersaoVigenteId.Should().Be(segunda.Id);
    }

    [Fact(DisplayName = "A publicação que não viu a vigente atual é recusada com conflito, sem versão nova")]
    public void Publicar_VigenteEsperadaErrada_Recusa()
    {
        TermoDeConfidencialidade termo = TermoDeConfidencialidade.RegistroInicial();
        VersaoDoTermoDeConfidencialidade primeira = termo.Publicar(TermosDeTeste.Conteudo(), TermosDeTeste.Autor, null, null, TermosDeTeste.PublicadoEm).Value!;

        Result<VersaoDoTermoDeConfidencialidade> resultado = termo.Publicar(TermosDeTeste.Conteudo("segunda"), TermosDeTeste.Autor, primeira, null, TermosDeTeste.PublicadoEm);

        resultado.Error!.Code.Should().Be(TermoErrorCodes.VigenteAlterado);
        termo.UltimoNumero.Should().Be(1);
        termo.VersaoVigenteId.Should().Be(primeira.Id);
    }

    [Fact(DisplayName = "O texto igual ao da vigente não se publica de novo")]
    public void Publicar_TextoIgualAoVigente_Recusa()
    {
        TermoDeConfidencialidade termo = TermoDeConfidencialidade.RegistroInicial();
        VersaoDoTermoDeConfidencialidade primeira = termo.Publicar(TermosDeTeste.Conteudo(), TermosDeTeste.Autor, null, null, TermosDeTeste.PublicadoEm).Value!;

        Result<VersaoDoTermoDeConfidencialidade> resultado = termo.Publicar(TermosDeTeste.Conteudo(), TermosDeTeste.Autor, primeira, primeira.Id, TermosDeTeste.PublicadoEm);

        resultado.Error!.Code.Should().Be(TermoErrorCodes.TextoIgualAoVigente);
        termo.UltimoNumero.Should().Be(1);
    }

    [Fact(DisplayName = "A versão vigente informada tem de ser a do registro: outra é defeito de quem lê")]
    public void Publicar_VigenteDivergenteDoRegistro_Lanca()
    {
        TermoDeConfidencialidade termo = TermoDeConfidencialidade.RegistroInicial();

        Action publicar = () => termo.Publicar(TermosDeTeste.Conteudo(), TermosDeTeste.Autor, TermosDeTeste.Publicada(), null, TermosDeTeste.PublicadoEm);

        publicar.Should().Throw<InvalidOperationException>();
    }

    [Fact(DisplayName = "A primeira versão sem exigência é recusada sem alterar o registro")]
    public void Publicar_PrimeiraSemExigencia_Recusa()
    {
        TermoDeConfidencialidade termo = TermoDeConfidencialidade.RegistroInicial();
        Result<VersaoDoTermoDeConfidencialidade> resultado = termo.Publicar(ConteudoSemExigencia(), TermosDeTeste.Autor, null, null, TermosDeTeste.PublicadoEm);

        resultado.Errors.Should().ContainSingle().Which.Should().Be(new FieldError("exigeNovoAceiteDeQuemJaTemAcesso",
            new DomainError(CodigosDeValidacao.Regra, "A primeira versão do termo é sempre exigida de quem tem perfil protegido. Informe que ela exige novo aceite.")));
        (termo.UltimoNumero, termo.NumeroDaVersaoExigida, termo.VersaoVigenteId).Should().Be((0, 0, (Guid?)null));
    }

    [Fact(DisplayName = "A segunda versão sem exigência mantém o número exigido")]
    public void Publicar_SegundaSemExigencia_MantemNumeroDaVersaoExigida()
    {
        TermoDeConfidencialidade termo = TermoDeConfidencialidade.RegistroInicial();
        VersaoDoTermoDeConfidencialidade primeira = termo.Publicar(TermosDeTeste.Conteudo(), TermosDeTeste.Autor, null, null, TermosDeTeste.PublicadoEm).Value!;
        VersaoDoTermoDeConfidencialidade segunda = termo.Publicar(ConteudoSemExigencia(), TermosDeTeste.Autor, primeira, primeira.Id, TermosDeTeste.PublicadoEm).Value!;

        segunda.ExigeNovoAceite.Should().BeFalse();
        (termo.UltimoNumero, termo.NumeroDaVersaoExigida, termo.VersaoVigenteId).Should().Be((2, 1, (Guid?)segunda.Id));
    }

    [Fact(DisplayName = "A vigente alterada é recusada antes da declaração da primeira versão")]
    public void Publicar_PrimeiraSemExigenciaEVigenteAlterada_RecusaConflito()
    {
        TermoDeConfidencialidade termo = TermoDeConfidencialidade.RegistroInicial();
        Result<VersaoDoTermoDeConfidencialidade> resultado = termo.Publicar(ConteudoSemExigencia(), TermosDeTeste.Autor, null, Guid.NewGuid(), TermosDeTeste.PublicadoEm);

        resultado.Error!.Code.Should().Be(TermoErrorCodes.VigenteAlterado);
        resultado.Errors[0].Field.Should().BeNull();
        termo.NumeroDaVersaoExigida.Should().Be(0);
    }

    private static ConteudoDoTermo ConteudoSemExigencia() =>
        ConteudoDoTermo.Criar(TermosDeTeste.Texto("segunda"), TermosDeTeste.Ato, false, new ConferenciaDoTextoFormatado()).Value!;

}
