using FluentValidation;
using CineCatalog_API.Application.DTOs;
using CineCatalog_API.Domain.Entities;

namespace CineCatalog_API.Application.Validators
{
    public class ReviewCreateRequestValidator : AbstractValidator<ReviewCreateRequest>
    {
        public ReviewCreateRequestValidator()
        {
            RuleFor(x => x.Rating)
                .InclusiveBetween(1, 5).WithMessage("A avaliação deve ser uma nota de 1 a 5.");

            RuleFor(x => x.Comment).Custom((comment, context) =>
            {
                if (Review.CommentError(comment) is { } error) context.AddFailure(error);
            });
        }
    }

    public class ReviewUpdateRequestValidator : AbstractValidator<ReviewUpdateRequest>
    {
        public ReviewUpdateRequestValidator()
        {
            RuleFor(x => x.Rating)
                .InclusiveBetween(1, 5).WithMessage("A avaliação deve ser uma nota de 1 a 5.");

            RuleFor(x => x.Comment).Custom((comment, context) =>
            {
                if (Review.CommentError(comment) is { } error) context.AddFailure(error);
            });
        }
    }
}
